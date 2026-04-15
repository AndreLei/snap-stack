using System.Text.Json;

namespace SnapStack.Import.Metadata;

public class TakeoutJsonReader : IMetadataReader
{
    public PhotoMetadata? Read(string imagePath)
    {
        var jsonPath = FindSidecarPath(imagePath);
        if (jsonPath is null) return null;

        try
        {
            var json = File.ReadAllText(jsonPath);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            return new PhotoMetadata
            {
                DateTaken = ParseTimestamp(root),
                Latitude = ParseCoordinate(root, "geoData", "latitude"),
                Longitude = ParseCoordinate(root, "geoData", "longitude"),
                Description = root.TryGetProperty("description", out var desc) ? desc.GetString() : null
            };
        }
        catch (JsonException)
        {
            // Malformed sidecar — treat as no metadata
            return null;
        }
    }

    private static string? FindSidecarPath(string imagePath)
    {
        // Try "photo.jpg.json" first, then "photo.json"
        var withExt = imagePath + ".json";
        if (File.Exists(withExt)) return withExt;

        var withoutExt = Path.ChangeExtension(imagePath, ".json");
        if (File.Exists(withoutExt)) return withoutExt;

        return null;
    }

    private static DateTime? ParseTimestamp(JsonElement root)
    {
        if (!root.TryGetProperty("photoTakenTime", out var timeObj)) return null;
        if (!timeObj.TryGetProperty("timestamp", out var ts)) return null;

        if (long.TryParse(ts.GetString(), out var seconds))
            return DateTime.UnixEpoch.AddSeconds(seconds);

        return null;
    }

    private static double? ParseCoordinate(JsonElement root, string section, string field)
    {
        if (!root.TryGetProperty(section, out var geo)) return null;
        if (!geo.TryGetProperty(field, out var val)) return null;

        // Use TryGetDouble to handle non-numeric field values gracefully
        if (!val.TryGetDouble(out var coord)) return null;

        // Google uses 0,0 as a sentinel for "no location data".
        // Photos actually taken at 0°N 0°E will incorrectly lose coordinates,
        // but this matches Google Takeout's convention.
        return coord is 0.0 ? null : coord;
    }
}
