using Microsoft.Extensions.DependencyInjection;
using SnapStack.Core.Geocoding;
using SnapStack.Core.Models;
using SnapStack.Core.Pipeline;
using SnapStack.Data.Repositories;
using SnapStack.Organize.Grouping;

namespace SnapStack.Organize;

public class OrganizeStep : IPipelineStep
{
    public string Name => "Organize";

    public async Task ExecuteAsync(PipelineContext context, CancellationToken ct)
    {
        var repo = context.Services.GetRequiredService<IPhotoRepository>();
        var strategy = context.Services.GetRequiredService<IGroupingStrategy>();
        var geocoder = context.Services.GetService<IReverseGeocoder>();

        var photos = await repo.GetByStatusAsync(PhotoStatus.Imported, ct);

        foreach (var photo in photos)
        {
            ct.ThrowIfCancellationRequested();

            if (geocoder is not null && photo.Latitude.HasValue && photo.Longitude.HasValue)
            {
                var location = geocoder.Lookup(photo.Latitude.Value, photo.Longitude.Value);
                if (location.HasValue)
                {
                    photo.Country = location.Value.CountryCode;
                    photo.City = location.Value.City;
                }
            }

            photo.OutputPath = Path.Combine(strategy.GetAlbumPath(photo), photo.FileName);
            photo.Status = PhotoStatus.Organized;
        }

        await repo.UpdateRangeAsync(photos, ct);
    }
}
