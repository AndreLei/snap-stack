using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SnapStack.Core.Models;
using SnapStack.Core.Pipeline;
using SnapStack.Data.Repositories;
using SnapStack.Deduplicate.Detection;
using SnapStack.Deduplicate.Analysis;
using SnapStack.Deduplicate.Faces;

namespace SnapStack.Deduplicate;

public class DeduplicateStep : IPipelineStep
{
    public string Name => "Deduplicate";

    public async Task ExecuteAsync(PipelineContext context, CancellationToken ct)
    {
        var logger = context.Services.GetService<ILogger<DeduplicateStep>>() ?? NullLogger<DeduplicateStep>.Instance;
        var repo = context.Services.GetRequiredService<IPhotoRepository>();

        var pending = await repo.GetByStatusAsync(PhotoStatus.Organized, ct);

        // Results are saved in batches as they complete, so an interrupted run resumes where it stopped.
        var toAnalyze = pending.Where(p => p.PerceptualHash is null || p.Sharpness is null).ToList();
        await ParallelBatchRunner.RunAsync<PhotoRecord, PhotoRecord>(
            toAnalyze,
            (photo, token) => Analyze(photo, logger, token),
            (batch, token) => repo.UpdateRangeAsync(batch, token),
            new ParallelBatchOptions("Analyzing", context.Options.MaxParallelism, Progress: context.Progress),
            ct);

        // Groups are rebuilt across already-processed photos on every run, so a later import is checked against
        // earlier ones and a different threshold takes effect without analyzing anything again.
        // Exported photos drop back to Deduplicated; the next export moves any whose group changed.
        var photos = await repo.GetByStatusesAsync([PhotoStatus.Organized, PhotoStatus.Deduplicated, PhotoStatus.Exported], ct);
        DuplicateGrouper.Assign(photos, context.Options.SimilarityThreshold, context.Options.MinSharpness);
        await PickByFacesAsync(photos, repo, context, logger, ct);

        foreach (var photo in photos)
            photo.Status = PhotoStatus.Deduplicated;

        await repo.UpdateRangeAsync(photos, ct);
    }

    // Face analysis is several times slower than hashing, so it only runs where it changes something: groups that
    // hold different shots. Groups are then resolved again with the eye counts in hand.
    private static async Task PickByFacesAsync(IReadOnlyList<PhotoRecord> photos, IPhotoRepository repo,
        PipelineContext context, ILogger logger, CancellationToken ct)
    {
        var groups = photos.Where(p => p.DuplicateGroupId is not null).GroupBy(p => p.DuplicateGroupId).ToList();
        // Byte-identical copies have the same faces: one decode per file, the result is shared below.
        var unanalyzedByFile = groups
            .Where(g => g.Select(p => p.FileHash).Distinct().Skip(1).Any())
            .SelectMany(g => g)
            .Where(p => p.FacesEyesOpen is null)
            .GroupBy(p => p.FileHash)
            .Select(copies => copies.OrderBy(p => p.OriginalPath, StringComparer.Ordinal).ToList())
            .ToList();

        if (unanalyzedByFile.Count > 0)
        {
            using var faces = new FaceAnalyzer();
            await ParallelBatchRunner.RunAsync<PhotoRecord, PhotoRecord>(
                unanalyzedByFile.Select(copies => copies[0]).ToList(),
                (photo, token) => AnalyzeFaces(photo, faces, logger, token),
                (batch, token) => repo.UpdateRangeAsync(batch, token),
                new ParallelBatchOptions("Checking faces", context.Options.MaxParallelism, Progress: context.Progress),
                ct);

            foreach (var copies in unanalyzedByFile)
            {
                var analyzed = copies[0];
                foreach (var copy in copies.Skip(1))
                    (copy.FacesEyesOpen, copy.FacesEyesClosed) = (analyzed.FacesEyesOpen, analyzed.FacesEyesClosed);
            }
        }

        foreach (var group in groups)
            DuplicateResolver.Resolve(group.ToList(), context.Options.MinSharpness);
    }

    private static ValueTask<PhotoRecord?> AnalyzeFaces(PhotoRecord photo, FaceAnalyzer faces, ILogger logger, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        try
        {
            var analysis = faces.Analyze(photo.OriginalPath);
            photo.FacesEyesOpen = analysis.FacesEyesOpen;
            photo.FacesEyesClosed = analysis.FacesEyesClosed;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not check faces in {Path}; its group is decided without them", photo.OriginalPath);
            photo.LastError = $"Face analysis failed: {ex.Message}";
            photo.FacesEyesOpen = 0;
            photo.FacesEyesClosed = 0;
        }

        return ValueTask.FromResult<PhotoRecord?>(photo);
    }

    // An undecodable image doesn't hold the photo back: it still takes part in exact-duplicate detection and moves on,
    // with the failure recorded in LastError (and the log) instead of being retried forever.
    private static ValueTask<PhotoRecord?> Analyze(PhotoRecord photo, ILogger logger, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        try
        {
            var analysis = ImageAnalyzer.Analyze(photo.OriginalPath);
            photo.PerceptualHash = unchecked((long)analysis.PerceptualHash);
            photo.Sharpness = analysis.Sharpness;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not analyze {Path}; it is only checked for exact duplicates and never counted as blurry", photo.OriginalPath);
            photo.LastError = $"Image analysis failed: {ex.Message}";
        }

        return ValueTask.FromResult<PhotoRecord?>(photo);
    }
}
