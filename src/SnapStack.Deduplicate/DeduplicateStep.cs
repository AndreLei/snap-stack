using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SnapStack.Core.Models;
using SnapStack.Core.Pipeline;
using SnapStack.Data.Repositories;
using SnapStack.Deduplicate.Detection;
using SnapStack.Deduplicate.Hashing;

namespace SnapStack.Deduplicate;

public class DeduplicateStep : IPipelineStep
{
    private const int DefaultMaxHammingDistance = 10;

    public string Name => "Deduplicate";

    public async Task ExecuteAsync(PipelineContext context, CancellationToken ct)
    {
        var logger = context.Services.GetService<ILogger<DeduplicateStep>>();
        var repo = context.Services.GetRequiredService<IPhotoRepository>();
        var photos = await repo.GetByStatusAsync(PhotoStatus.Organized, ct);

        if (photos.Count == 0) return;

        foreach (var photo in photos)
        {
            ct.ThrowIfCancellationRequested();

            if (photo.PerceptualHash is not null) continue;

            try
            {
                if (File.Exists(photo.OriginalPath))
                    photo.PerceptualHash = await PerceptualHasher.ComputeHashAsync(photo.OriginalPath, ct);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Could not compute perceptual hash for {Path}; skipping", photo.OriginalPath);
            }
        }

        // Pass 1: exact duplicates
        var exactGroups = DuplicateDetector.FindExactDuplicates(photos);
        var processedIds = new HashSet<Guid>();

        foreach (var group in exactGroups)
        {
            DuplicateResolver.Resolve(group);
            foreach (var p in group)
                processedIds.Add(p.Id);
        }

        // Pass 2: near-duplicates (only unprocessed photos)
        var remaining = photos.Where(p => !processedIds.Contains(p.Id)).ToList();
        var nearGroups = DuplicateDetector.FindNearDuplicates(remaining, DefaultMaxHammingDistance);

        foreach (var group in nearGroups)
        {
            DuplicateResolver.Resolve(group);
            foreach (var p in group)
                processedIds.Add(p.Id);
        }

        // Update status for all photos
        foreach (var photo in photos)
            photo.Status = PhotoStatus.Deduplicated;

        await repo.UpdateRangeAsync(photos, ct);
    }
}
