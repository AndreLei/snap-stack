using SnapStack.Core.Models;

namespace SnapStack.Organize.Grouping;

public class CountryCityGroupingStrategy : IGroupingStrategy
{
    private static readonly HashSet<char> InvalidFolderChars = [.. Path.GetInvalidFileNameChars()];

    public string GetAlbumPath(PhotoRecord photo)
    {
        var hasLocation = !string.IsNullOrEmpty(photo.Country) || !string.IsNullOrEmpty(photo.City);
        var hasDate = photo.DateTaken.HasValue;

        if (!hasLocation && !hasDate)
            return "Unsorted";

        var datePart = hasDate ? photo.DateTaken!.Value.ToString("yyyy-MM-dd") : "Unknown Date";

        if (!hasLocation)
            return Path.Combine("Unknown Location", datePart);

        var country = !string.IsNullOrEmpty(photo.Country) ? SanitizeFolderName(photo.Country) : "Unknown Country";
        var city = !string.IsNullOrEmpty(photo.City) ? SanitizeFolderName(photo.City) : "Unknown City";

        return Path.Combine(country, city, datePart);
    }

    // GeoNames names can contain characters Windows rejects in folder names (e.g. '/', ':', '?'),
    // and a trailing dot or space is silently stripped by Windows, so normalize both.
    private static string SanitizeFolderName(string name)
    {
        var cleaned = new string(name.Select(c => InvalidFolderChars.Contains(c) ? '_' : c).ToArray())
            .Trim()
            .TrimEnd('.');
        return cleaned.Length == 0 ? "_" : cleaned;
    }
}
