using System.Collections.Concurrent;
using SnapStack.Core.Geocoding;

namespace SnapStack.Organize.Geocoding;

public class GeoNamesGeocoder : IReverseGeocoder
{
    // ~1 km cells: photos from the same place share a lookup, which matters because each miss scans every city.
    private const double CacheCellDegrees = 0.01;

    private readonly GeoNameEntry[] _entries;
    private readonly ConcurrentDictionary<(int Lat, int Lon), (string City, string CountryCode)?> _cache = new();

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

        var cell = ((int)Math.Round(latitude / CacheCellDegrees), (int)Math.Round(longitude / CacheCellDegrees));
        return _cache.GetOrAdd(cell, c => FindNearest(c.Lat * CacheCellDegrees, c.Lon * CacheCellDegrees));
    }

    // Equirectangular distance is only used to rank candidates, so it can skip Haversine's trig per city;
    // it is accurate enough for nearest-city ranking everywhere except right at the poles.
    private (string City, string CountryCode) FindNearest(double latitude, double longitude)
    {
        var cosLat = Math.Cos(latitude * Math.PI / 180.0);
        var nearest = _entries[0];
        var minDistance = double.MaxValue;

        foreach (var entry in _entries)
        {
            var dLat = entry.Latitude - latitude;
            var dLon = Math.Abs(entry.Longitude - longitude);
            if (dLon > 180) dLon = 360 - dLon;

            var x = dLon * cosLat;
            var distance = dLat * dLat + x * x;
            if (distance < minDistance)
            {
                minDistance = distance;
                nearest = entry;
            }
        }

        return (nearest.City, nearest.CountryCode);
    }

    private static GeoNameEntry? ParseLine(string line)
    {
        var fields = line.Split('\t');
        if (fields.Length < 9) return null;

        // PPLX entries are sections of a city (central Barcelona is "Eixample"); album names want the city itself.
        if (fields[7] == "PPLX") return null;

        if (!double.TryParse(fields[4], System.Globalization.CultureInfo.InvariantCulture, out var lat) ||
            !double.TryParse(fields[5], System.Globalization.CultureInfo.InvariantCulture, out var lon))
            return null;

        return new GeoNameEntry(
            City: fields[1],
            CountryCode: fields[8],
            Latitude: lat,
            Longitude: lon);
    }
}
