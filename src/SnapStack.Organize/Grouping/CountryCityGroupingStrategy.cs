using SnapStack.Core.Models;

namespace SnapStack.Organize.Grouping;

public class CountryCityGroupingStrategy : IGroupingStrategy
{
    public string GetAlbumPath(PhotoRecord photo)
    {
        var hasLocation = !string.IsNullOrEmpty(photo.Country) || !string.IsNullOrEmpty(photo.City);
        var hasDate = photo.DateTaken.HasValue;

        if (!hasLocation && !hasDate)
            return "Unsorted";

        var datePart = hasDate ? photo.DateTaken!.Value.ToString("yyyy-MM-dd") : "Unknown Date";

        if (!hasLocation)
            return Path.Combine("Unknown Location", datePart);

        var country = !string.IsNullOrEmpty(photo.Country) ? photo.Country : "Unknown Country";
        var city = !string.IsNullOrEmpty(photo.City) ? photo.City : "Unknown City";

        return Path.Combine(country, city, datePart);
    }
}
