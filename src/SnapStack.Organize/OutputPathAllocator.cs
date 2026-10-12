namespace SnapStack.Organize;

/// <summary>
/// Hands out output paths that are unique case-insensitively. Collisions are routine at scale: camera
/// counters wrap at IMG_9999 and several devices shoot on the same day, so "photo.jpg" becomes "photo (2).jpg".
/// </summary>
public class OutputPathAllocator
{
    private readonly HashSet<string> _used;

    public OutputPathAllocator(IEnumerable<string> alreadyUsed)
        => _used = new HashSet<string>(alreadyUsed, StringComparer.OrdinalIgnoreCase);

    public string Allocate(string albumPath, string fileName)
    {
        var candidate = Path.Combine(albumPath, fileName);
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);

        for (var n = 2; !_used.Add(candidate); n++)
            candidate = Path.Combine(albumPath, $"{stem} ({n}){extension}");

        return candidate;
    }
}
