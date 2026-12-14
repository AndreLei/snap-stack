namespace SnapStack.Organize.Grouping;

public static class FolderName
{
    private static readonly HashSet<char> InvalidChars = [.. Path.GetInvalidFileNameChars()];

    /// <summary>
    /// Makes a place name safe as a folder name: GeoNames names can contain characters Windows rejects
    /// (e.g. '/', ':', '?'), and Windows silently strips a trailing dot or space.
    /// </summary>
    public static string Sanitize(string name)
    {
        var cleaned = new string(name.Select(c => InvalidChars.Contains(c) ? '_' : c).ToArray())
            .Trim()
            .TrimEnd('.');
        return cleaned.Length == 0 ? "_" : cleaned;
    }
}
