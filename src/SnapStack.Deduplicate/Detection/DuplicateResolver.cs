using SnapStack.Core.Models;

namespace SnapStack.Deduplicate.Detection;

public static class DuplicateResolver
{
    public static void Resolve(List<PhotoRecord> group)
    {
        var groupId = Guid.NewGuid();

        var preferred = group
            .OrderByDescending(p => p.FileSize)
            .ThenBy(p => p.FileName, StringComparer.Ordinal)
            .First();

        foreach (var photo in group)
        {
            photo.DuplicateGroupId = groupId;
            photo.IsPreferred = photo.Id == preferred.Id;
        }
    }
}
