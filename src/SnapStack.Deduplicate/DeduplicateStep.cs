using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SnapStack.Core.Models;
using SnapStack.Core.Pipeline;
using SnapStack.Data.Repositories;
using SnapStack.Deduplicate.Detection;
using SnapStack.Deduplicate.Hashing;

namespace SnapStack.Deduplicate;

public class DeduplicateStep : IPipelineStep
{
    public string Name => "Deduplicate";

    public async Task ExecuteAsync(PipelineContext context, CancellationToken ct)
    {
        var logger = context.Services.GetService<ILogger<DeduplicateStep>>() ?? NullLogger<DeduplicateStep>.Instance;
        var repo = context.Services.GetRequiredService<IPhotoRepository>();

        var pending = await repo.GetByStatusAsync(PhotoStatus.Organized, ct);
        if (pending.Count == 0) return;

        // Hashes are saved in batches as they complete, so an interrupted run resumes where it stopped.
        var toHash = pending.Where(p => p.PerceptualHash is null).ToList();
        await ParallelBatchRunner.RunAsync<PhotoRecord, PhotoRecord>(
            toHash,
            (photo, token) => ComputeHashAsync(photo, logger, token),
            (batch, token) => repo.UpdateRangeAsync(batch, token),
            new ParallelBatchOptions("Hashing", context.Options.MaxParallelism, Progress: context.Progress),
            ct);

        // Regroup across already-deduplicated photos too, so a later import is checked against earlier ones.
        var photos = await repo.GetByStatusesAsync([PhotoStatus.Organized, PhotoStatus.Deduplicated], ct);
        DuplicateGrouper.Assign(photos, context.Options.SimilarityThreshold);

        foreach (var photo in photos)
            photo.Status = PhotoStatus.Deduplicated;

        await repo.UpdateRangeAsync(photos, ct);
    }

    // A failed hash doesn't hold the photo back: it still takes part in exact-duplicate detection and moves on,
    // with the failure recorded in LastError (and the log) instead of being retried forever.
    private static async ValueTask<PhotoRecord?> ComputeHashAsync(PhotoRecord photo, ILogger logger, CancellationToken ct)
    {
        try
        {
            photo.PerceptualHash = unchecked((long)await PerceptualHasher.ComputeHashAsync(photo.OriginalPath, ct));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not compute perceptual hash for {Path}; only exact duplicates will be detected", photo.OriginalPath);
            photo.LastError = $"Perceptual hash failed: {ex.Message}";
        }

        return photo;
    }
}
