using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SnapStack.Core.Geocoding;
using SnapStack.Core.Models;
using SnapStack.Core.Pipeline;
using SnapStack.Data.Repositories;
using SnapStack.Organize.Grouping;

namespace SnapStack.Organize;

public class OrganizeStep : IPipelineStep
{
    private const string Activity = "Organizing";

    public string Name => "Organize";

    public async Task ExecuteAsync(PipelineContext context, CancellationToken ct)
    {
        var repo = context.Services.GetRequiredService<IPhotoRepository>();
        var strategy = context.Services.GetRequiredService<IGroupingStrategy>();
        var geocoder = context.Services.GetService<IReverseGeocoder>();
        var logger = context.Services.GetService<ILogger<OrganizeStep>>() ?? NullLogger<OrganizeStep>.Instance;

        // Sorted so collision suffixes ("photo (2).jpg") are assigned deterministically across runs.
        var photos = (await repo.GetByStatusAsync(PhotoStatus.Imported, ct))
            .OrderBy(p => p.OriginalPath, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (photos.Count == 0) return;

        if (geocoder is null)
            logger.LogWarning("No reverse geocoder configured; albums will not carry place names");

        for (var i = 0; geocoder is not null && i < photos.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            Geocode(photos[i], geocoder, logger);
            context.Progress?.Report(new PipelineProgress(Activity, i + 1, photos.Count));
        }

        var albumPaths = strategy.GetAlbumPaths(photos);
        var allocator = new OutputPathAllocator(await repo.GetOutputPathsAsync(ct));

        for (var i = 0; i < photos.Count; i++)
        {
            photos[i].OutputPath = allocator.Allocate(albumPaths[i], ChronologicalFileName(photos[i]));
            photos[i].Status = PhotoStatus.Organized;
        }

        await repo.UpdateRangeAsync(photos, ct);
    }

    // Camera file names sort per device ("DSC_0412" vs "IMG_20240315_101500" vs "PXL_..."); the capture time
    // in front makes an album folder read in the order things happened, whichever device took the photo.
    private static string ChronologicalFileName(PhotoRecord photo)
        => photo.DateTaken is { } taken ? $"{taken:yyyyMMdd_HHmmss}_{photo.FileName}" : photo.FileName;

    private static void Geocode(PhotoRecord photo, IReverseGeocoder geocoder, ILogger logger)
    {
        if (!photo.Latitude.HasValue || !photo.Longitude.HasValue) return;

        try
        {
            var location = geocoder.Lookup(photo.Latitude.Value, photo.Longitude.Value);
            if (location.HasValue)
            {
                photo.Country = location.Value.CountryCode;
                photo.City = location.Value.City;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Reverse geocoding failed for {Path}; filing without location", photo.OriginalPath);
            photo.LastError = $"Geocoding failed: {ex.Message}";
        }
    }
}
