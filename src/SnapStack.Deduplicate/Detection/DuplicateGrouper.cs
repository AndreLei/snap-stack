using SnapStack.Core.Models;

namespace SnapStack.Deduplicate.Detection;

public static class DuplicateGrouper
{
    // Hash distance up to which two photos count as the same image even without matching capture times.
    // A recompressed, downsized copy measured 0-3 bits away from its original; unrelated photos 18 or more.
    private const int ResaveDistance = 4;

    /// <summary>
    /// Recomputes duplicate groups from scratch for <paramref name="photos"/>. Three kinds of evidence link
    /// photos into one group: identical bytes, the same image saved again (any date), and shots of the same
    /// scene taken close together. The look-alike checks run on one photo per distinct file; its exact copies
    /// follow it into the group.
    /// </summary>
    public static void Assign(IReadOnlyList<PhotoRecord> photos, int maxHammingDistance, double minSharpness = 0)
    {
        var index = new Dictionary<Guid, int>(photos.Count);
        for (var i = 0; i < photos.Count; i++)
        {
            index[photos[i].Id] = i;
            photos[i].DuplicateGroupId = null;
            photos[i].DuplicateKind = DuplicateKind.None;
            photos[i].IsPreferred = true;
        }

        var distinctFiles = photos
            .GroupBy(p => p.FileHash)
            .Select(copies => copies.MinBy(p => p.OriginalPath, StringComparer.Ordinal)!)
            .ToList();

        List<List<PhotoRecord>> linked =
        [
            .. DuplicateDetector.FindExactDuplicates(photos),
            .. DuplicateDetector.FindResaves(distinctFiles, Math.Min(ResaveDistance, maxHammingDistance)),
            .. DuplicateDetector.FindBursts(distinctFiles, maxHammingDistance)
        ];

        var sets = new DisjointSets(photos.Count);
        foreach (var group in linked)
            foreach (var photo in group.Skip(1))
                sets.Union(index[group[0].Id], index[photo.Id]);

        foreach (var members in sets.Groups(minSize: 2))
            DuplicateResolver.Resolve(members.Select(i => photos[i]).ToList(), minSharpness);
    }
}
