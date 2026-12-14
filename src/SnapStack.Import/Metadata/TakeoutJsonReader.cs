using System.Text.Json;

namespace SnapStack.Import.Metadata;

/// <param name="inputRoot">The import folder; sidecars are only looked for inside it.</param>
public class TakeoutJsonReader(string inputRoot) : IMetadataReader
{
    private readonly TakeoutSidecarLocator _locator = new(inputRoot);

    public PhotoMetadata? Read(string imagePath)
    {
        var jsonPath = _locator.Find(imagePath);
        if (jsonPath is null) return null;

        try
        {
            using var stream = File.OpenRead(jsonPath);
            using var doc = JsonDocument.Parse(stream);
            var root = doc.RootElement;

            return new PhotoMetadata
            {
                DateTakenUtc = ParseTimestamp(root),
                Latitude = ParseCoordinate(root, "geoData", "latitude"),
                Longitude = ParseCoordinate(root, "geoData", "longitude"),
                Views = ParseViews(root)
            };
        }
        catch (JsonException)
        {
            // Malformed sidecar — treat as no metadata
            return null;
        }
    }

    private static DateTime? ParseTimestamp(JsonElement root)
    {
        if (!root.TryGetProperty("photoTakenTime", out var timeObj)) return null;
        if (!timeObj.TryGetProperty("timestamp", out var ts)) return null;

        var seconds = ts.ValueKind switch
        {
            JsonValueKind.String when long.TryParse(ts.GetString(), out var s) => s,
            JsonValueKind.Number when ts.TryGetInt64(out var n) => n,
            _ => 0L
        };

        // Takeout uses 0 when the capture time is unknown.
        return seconds > 0 ? DateTime.UnixEpoch.AddSeconds(seconds) : null;
    }

    // Takeout writes the count as a string, e.g. "imageViews": "24".
    private static int? ParseViews(JsonElement root) =>
        root.TryGetProperty("imageViews", out var views)
        && views.ValueKind == JsonValueKind.String
        && int.TryParse(views.GetString(), out var count)
            ? count
            : null;

    private static double? ParseCoordinate(JsonElement root, string section, string field)
    {
        if (!root.TryGetProperty(section, out var geo)) return null;
        if (!geo.TryGetProperty(field, out var val)) return null;

        // Use TryGetDouble to handle non-numeric field values gracefully
        if (val.ValueKind != JsonValueKind.Number || !val.TryGetDouble(out var coord)) return null;

        // Google uses 0,0 as a sentinel for "no location data".
        // Photos actually taken at 0°N 0°E will incorrectly lose coordinates,
        // but this matches Google Takeout's convention.
        return coord is 0.0 ? null : coord;
    }
}
