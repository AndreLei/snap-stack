using SnapStack.Core.Models;

namespace SnapStack.Organize.Grouping;

/// <summary>
/// Date first: <c>2024/2024-03-15 Barcelona</c>. Every photo of a day organized in one batch lands in one folder,
/// named after the place most of that day's located photos were taken, so photos without GPS (cameras, messenger copies)
/// stay next to the ones that have it. Photos without a date go to <c>Undated</c>.
/// </summary>
public class DateGroupingStrategy : IGroupingStrategy
{
    public const string UndatedFolder = "Undated";

    public IReadOnlyList<string> GetAlbumPaths(IReadOnlyList<PhotoRecord> photos)
    {
        var folderByDay = photos
            .Where(p => p.DateTaken.HasValue)
            .GroupBy(p => p.DateTaken!.Value.Date)
            .ToDictionary(day => day.Key, day => DayFolder(day.Key, MainCity(day)));

        return photos
            .Select(p => p.DateTaken.HasValue ? folderByDay[p.DateTaken.Value.Date] : UndatedFolder)
            .ToList();
    }

    private static string DayFolder(DateTime day, string? city)
    {
        var name = city is null ? $"{day:yyyy-MM-dd}" : $"{day:yyyy-MM-dd} {FolderName.Sanitize(city)}";
        return Path.Combine($"{day:yyyy}", name);
    }

    private static string? MainCity(IEnumerable<PhotoRecord> day) => day
        .Where(p => !string.IsNullOrEmpty(p.City))
        .GroupBy(p => p.City!)
        .OrderByDescending(city => city.Count())
        .ThenBy(city => city.Key, StringComparer.Ordinal)
        .FirstOrDefault()?.Key;
}
