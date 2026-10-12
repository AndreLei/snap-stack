using SnapStack.Core.Models;

namespace SnapStack.Deduplicate.Detection;

public static class DuplicateResolver
{
    /// <summary>
    /// Assigns a new group id and picks the preferred photo: highest resolution, then largest file,
    /// then earliest file name (path as a final deterministic tiebreak). The others get <paramref name="kind"/>.
    /// </summary>
    public static Guid Resolve(IReadOnlyList<PhotoRecord> group, DuplicateKind kind)
    {
        var groupId = Guid.NewGuid();

        var preferred = group
            .OrderByDescending(p => (long)(p.Width ?? 0) * (p.Height ?? 0))
            .ThenByDescending(p => p.FileSize)
            .ThenBy(p => p.FileName, StringComparer.Ordinal)
            .ThenBy(p => p.OriginalPath, StringComparer.Ordinal)
            .First();

        foreach (var photo in group)
        {
            photo.DuplicateGroupId = groupId;
            photo.IsPreferred = photo.Id == preferred.Id;
            photo.DuplicateKind = photo.IsPreferred ? DuplicateKind.None : kind;
        }

        return groupId;
    }
}
