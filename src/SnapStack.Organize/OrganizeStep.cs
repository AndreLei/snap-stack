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
            logger.LogWarning("No reverse geocoder configured; photos with GPS will be filed under Unknown Location");

        var allocator = new OutputPathAllocator(await repo.GetOutputPathsAsync(ct));

        for (var i = 0; i < photos.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var photo = photos[i];

            if (geocoder is not null)
                Geocode(photo, geocoder, logger);

            photo.OutputPath = allocator.Allocate(strategy.GetAlbumPath(photo), photo.FileName);
            photo.Status = PhotoStatus.Organized;
            context.Progress?.Report(new PipelineProgress(Activity, i + 1, photos.Count));
        }

        await repo.UpdateRangeAsync(photos, ct);
    }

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
