using SnapStack.Core.Models;

namespace SnapStack.Deduplicate.Detection;

public static class DuplicateGrouper
{
    /// <summary>
    /// Recomputes duplicate groups from scratch for <paramref name="photos"/>. Exact copies are grouped first;
    /// near-duplicate detection then runs on one representative per exact group, and when two representatives
    /// are similar their exact copies follow them into the merged group.
    /// </summary>
    public static void Assign(IReadOnlyList<PhotoRecord> photos, int maxHammingDistance)
    {
        foreach (var photo in photos)
        {
            photo.DuplicateGroupId = null;
            photo.DuplicateKind = DuplicateKind.None;
            photo.IsPreferred = true;
        }

        var exactGroups = new Dictionary<Guid, List<PhotoRecord>>();
        foreach (var group in DuplicateDetector.FindExactDuplicates(photos))
            exactGroups[DuplicateResolver.Resolve(group, DuplicateKind.Exact)] = group;

        var representatives = photos.Where(p => p.IsPreferred);
        foreach (var group in DuplicateDetector.FindNearDuplicates(representatives, maxHammingDistance))
        {
            var copies = group
                .Where(p => p.DuplicateGroupId.HasValue)
                .SelectMany(p => exactGroups[p.DuplicateGroupId!.Value])
                .Where(p => !p.IsPreferred)
                .ToList();

            var groupId = DuplicateResolver.Resolve(group, DuplicateKind.Similar);
            foreach (var copy in copies)
                copy.DuplicateGroupId = groupId;
        }
    }
}
