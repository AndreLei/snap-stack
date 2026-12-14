using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace SnapStack.Import.Metadata;

/// <summary>
/// Finds the Google Takeout JSON sidecar for an image. Takeout naming is inconsistent across export
/// versions: <c>photo.jpg.json</c>, <c>photo.json</c>, <c>photo.jpg.supplemental-metadata.json</c>,
/// names truncated to ~51 characters, <c>photo.jpg(1).json</c> for <c>photo(1).jpg</c>, and
/// <c>-edited</c> copies that share the original's sidecar.
/// <para>
/// A large export arrives as several archives, and a photo's sidecar is often in a different archive than the
/// photo. When the archives are extracted side by side (<c>part-001/Takeout/...</c>, <c>part-002/Takeout/...</c>)
/// the same album folder of every part is searched, but never outside the search root (the import folder).
/// </para>
/// </summary>
public partial class TakeoutSidecarLocator(string searchRoot)
{
    private const string SupplementalSuffix = ".supplemental-metadata";
    private const string EditedSuffix = "-edited";

    // Below this length a partial name is too ambiguous to be a truncated sidecar (e.g. "IMG_1" vs "IMG_12.jpg").
    private const int MinTruncatedStemLength = 40;

    private const string TakeoutFolderName = "Takeout";

    private readonly string _searchRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(searchRoot));

    // Per photo folder: sidecar file name → full path, across all parts of the export, plus the names as an array
    // for the prefix searches.
    private readonly ConcurrentDictionary<string, (Dictionary<string, string> Paths, string[] Names)> _sidecarsByDirectory =
        new(StringComparer.OrdinalIgnoreCase);

    public string? Find(string imagePath)
    {
        var directory = Path.GetDirectoryName(imagePath) ?? ".";
        var (sidecars, jsonFiles) = _sidecarsByDirectory.GetOrAdd(directory, ListSidecars);
        if (jsonFiles.Length == 0) return null;

        var (baseName, duplicateSuffix) = SplitDuplicateSuffix(Path.GetFileName(imagePath));

        var match = FindFor(baseName, duplicateSuffix, jsonFiles);
        if (match is null && TryStripEdited(baseName, out var originalName))
            match = FindFor(originalName, duplicateSuffix, jsonFiles);

        return match is null ? null : sidecars[match];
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

    // The photo's own folder comes first, so its sidecar wins if two parts hold one with the same name.
    private (Dictionary<string, string> Paths, string[] Names) ListSidecars(string directory)
    {
        var sidecars = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var folder in SameFolderInAllParts(directory))
        {
            try
            {
                foreach (var path in Directory.EnumerateFiles(folder, "*.json"))
                    sidecars.TryAdd(Path.GetFileName(path), path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // An unreadable folder only means its sidecars are not used.
            }
        }

        return (sidecars, sidecars.Keys.ToArray());
    }

    /// <summary>
    /// For <c>X/part-001/Takeout/Google Photos/Album</c>: that folder, then <c>X/*/Takeout/Google Photos/Album</c>,
    /// as long as X is the search root or inside it. An export extracted straight into the root has no sibling parts.
    /// </summary>
    private IEnumerable<string> SameFolderInAllParts(string directory)
    {
        yield return directory;

        var takeoutIndex = directory.LastIndexOf(
            Path.DirectorySeparatorChar + TakeoutFolderName + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        if (takeoutIndex <= 0) yield break;

        var partRoot = directory[..takeoutIndex];
        var relative = directory[(takeoutIndex + 1)..];
        var partsParent = Path.GetDirectoryName(partRoot);
        if (partsParent is null || !IsWithinSearchRoot(partsParent)) yield break;

        IEnumerable<string> parts;
        try
        {
            parts = Directory.EnumerateDirectories(partsParent).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            yield break;
        }

        foreach (var part in parts)
        {
            var candidate = Path.Combine(part, relative);
            if (!candidate.Equals(directory, StringComparison.OrdinalIgnoreCase) && Directory.Exists(candidate))
                yield return candidate;
        }
    }

    private bool IsWithinSearchRoot(string folder)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        return full.Equals(_searchRoot, StringComparison.OrdinalIgnoreCase)
            || full.StartsWith(_searchRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"^(?<name>.+?)(?<dup>\(\d+\))(?<ext>\.[^.]+)$")]
    private static partial Regex DuplicateSuffixPattern();
}
