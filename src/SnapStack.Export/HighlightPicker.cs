using SnapStack.Core.Models;

namespace SnapStack.Export;

/// <summary>
/// Picks a short list to start an album from: per album folder (one day and place) about the square root of its
/// kept photos, so a single photo stays, 25 give 5 and a 100-photo holiday day gives 10.
/// </summary>
public static class HighlightPicker
{
    public static IReadOnlyList<PhotoRecord> Pick(IEnumerable<PhotoRecord> keptPhotos) =>
        keptPhotos
            .GroupBy(p => Path.GetDirectoryName(p.OutputPath) ?? string.Empty)
            .SelectMany(folder => folder
                // Views first: how often a photo was opened in Google Photos is the one signal of what people
                // actually liked. Comparing within a day keeps old photos, which had years to collect views,
                // from crowding out recent ones.
                .OrderByDescending(p => p.Views ?? 0)
                .ThenByDescending(p => (p.FacesEyesOpen ?? 0) - (p.FacesEyesClosed ?? 0))
                .ThenByDescending(p => p.Sharpness ?? 0)
                .ThenBy(p => p.OutputPath, StringComparer.Ordinal)
                .Take((int)Math.Ceiling(Math.Sqrt(folder.Count()))))
            .ToList();
}
