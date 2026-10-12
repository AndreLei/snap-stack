using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace SnapStack.Import.Metadata;

/// <summary>
/// Finds the Google Takeout JSON sidecar for an image. Takeout naming is inconsistent across export
/// versions: <c>photo.jpg.json</c>, <c>photo.json</c>, <c>photo.jpg.supplemental-metadata.json</c>,
/// names truncated to ~51 characters, <c>photo.jpg(1).json</c> for <c>photo(1).jpg</c>, and
/// <c>-edited</c> copies that share the original's sidecar.
/// </summary>
public partial class TakeoutSidecarLocator
{
    private const string SupplementalSuffix = ".supplemental-metadata";
    private const string EditedSuffix = "-edited";

    // Below this length a partial name is too ambiguous to be a truncated sidecar (e.g. "IMG_1" vs "IMG_12.jpg").
    private const int MinTruncatedStemLength = 40;

    private readonly ConcurrentDictionary<string, string[]> _jsonFilesByDirectory = new(StringComparer.OrdinalIgnoreCase);

    public string? Find(string imagePath)
    {
        var directory = Path.GetDirectoryName(imagePath) ?? ".";
        var jsonFiles = _jsonFilesByDirectory.GetOrAdd(directory, ListJsonFiles);
        if (jsonFiles.Length == 0) return null;

        var (baseName, duplicateSuffix) = SplitDuplicateSuffix(Path.GetFileName(imagePath));

        var match = FindFor(baseName, duplicateSuffix, jsonFiles);
        if (match is null && TryStripEdited(baseName, out var originalName))
            match = FindFor(originalName, duplicateSuffix, jsonFiles);

        return match is null ? null : Path.Combine(directory, match);
    }

    private static string? FindFor(string baseName, string duplicateSuffix, string[] jsonFiles)
    {
        string[] exactCandidates =
        [
            baseName + SupplementalSuffix + duplicateSuffix + ".json",
            baseName + duplicateSuffix + ".json",
            Path.GetFileNameWithoutExtension(baseName) + duplicateSuffix + ".json"
        ];

        foreach (var candidate in exactCandidates)
        {
            var hit = jsonFiles.FirstOrDefault(f => f.Equals(candidate, StringComparison.OrdinalIgnoreCase));
            if (hit is not null) return hit;
        }

        return FindTruncated(baseName, duplicateSuffix, jsonFiles);
    }

    private static string? FindTruncated(string baseName, string duplicateSuffix, string[] jsonFiles)
    {
        var fullStem = baseName + SupplementalSuffix;
        string? best = null;
        var bestLength = 0;

        foreach (var file in jsonFiles)
        {
            var stem = Path.GetFileNameWithoutExtension(file);
            if (duplicateSuffix.Length > 0)
            {
                if (!stem.EndsWith(duplicateSuffix, StringComparison.OrdinalIgnoreCase)) continue;
                stem = stem[..^duplicateSuffix.Length];
            }

            if (stem.Length < MinTruncatedStemLength || stem.Length <= bestLength) continue;
            if (!fullStem.StartsWith(stem, StringComparison.OrdinalIgnoreCase)) continue;

            best = file;
            bestLength = stem.Length;
        }

        return best;
    }

    /// <summary>"photo(1).jpg" → ("photo.jpg", "(1)").</summary>
    private static (string BaseName, string DuplicateSuffix) SplitDuplicateSuffix(string fileName)
    {
        var match = DuplicateSuffixPattern().Match(fileName);
        return match.Success
            ? (match.Groups["name"].Value + match.Groups["ext"].Value, match.Groups["dup"].Value)
            : (fileName, "");
    }

    private static bool TryStripEdited(string fileName, out string originalName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        if (stem.EndsWith(EditedSuffix, StringComparison.OrdinalIgnoreCase))
        {
            originalName = stem[..^EditedSuffix.Length] + Path.GetExtension(fileName);
            return true;
        }

        originalName = fileName;
        return false;
    }

    private static string[] ListJsonFiles(string directory)
    {
        try
        {
            return Directory.EnumerateFiles(directory, "*.json")
                .Select(Path.GetFileName)
                .OfType<string>()
                .ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    [GeneratedRegex(@"^(?<name>.+?)(?<dup>\(\d+\))(?<ext>\.[^.]+)$")]
    private static partial Regex DuplicateSuffixPattern();
}
