using SnapStack.Core.Geocoding;

namespace SnapStack.Organize.Geocoding;

public class GeoNamesGeocoder : IReverseGeocoder
{
    private readonly GeoNameEntry[] _entries;

    private GeoNamesGeocoder(GeoNameEntry[] entries) => _entries = entries;

    public static async Task<GeoNamesGeocoder> LoadAsync(string citiesFilePath, CancellationToken ct = default)
    {
        var lines = await File.ReadAllLinesAsync(citiesFilePath, ct);
        var entries = lines
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(ParseLine)
            .Where(e => e.HasValue)
            .Select(e => e!.Value)
            .ToArray();

        return new GeoNamesGeocoder(entries);
    }

    public (string City, string CountryCode)? Lookup(double latitude, double longitude)
    {
        if (_entries.Length == 0) return null;

        var nearest = _entries[0];
        var minDist = HaversineDistance(latitude, longitude, nearest.Latitude, nearest.Longitude);

        for (var i = 1; i < _entries.Length; i++)
        {
            var dist = HaversineDistance(latitude, longitude, _entries[i].Latitude, _entries[i].Longitude);
            if (dist < minDist)
            {
                minDist = dist;
                nearest = _entries[i];
            }
        }

        return (nearest.City, nearest.CountryCode);
    }

    private static GeoNameEntry? ParseLine(string line)
    {
        var fields = line.Split('\t');
        if (fields.Length < 9) return null;

        if (!double.TryParse(fields[4], System.Globalization.CultureInfo.InvariantCulture, out var lat) ||
            !double.TryParse(fields[5], System.Globalization.CultureInfo.InvariantCulture, out var lon))
            return null;

        return new GeoNameEntry(
            City: fields[1],
            CountryCode: fields[8],
            Latitude: lat,
            Longitude: lon);
    }

    private static double HaversineDistance(double lat1, double lon1, double lat2, double lon2)
    {
        const double r = 6371.0;
        var dLat = ToRadians(lat2 - lat1);
        var dLon = ToRadians(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return r * 2.0 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;
}
