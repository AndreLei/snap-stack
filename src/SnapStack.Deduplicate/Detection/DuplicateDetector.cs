using SnapStack.Core.Models;
using SnapStack.Deduplicate.Hashing;

namespace SnapStack.Deduplicate.Detection;

public static class DuplicateDetector
{
    private static readonly TimeSpan TimeWindow = TimeSpan.FromHours(1);

    public static List<List<PhotoRecord>> FindExactDuplicates(List<PhotoRecord> photos)
    {
        return photos
            .GroupBy(p => p.FileHash)
            .Where(g => g.Count() > 1)
            .Select(g => g.ToList())
            .ToList();
    }

    public static List<List<PhotoRecord>> FindNearDuplicates(List<PhotoRecord> photos, int maxHammingDistance)
    {
        var withHash = photos.Where(p => p.PerceptualHash is not null).ToList();
        if (withHash.Count == 0) return [];

        var visited = new HashSet<Guid>();
        var groups = new List<List<PhotoRecord>>();

        // Greedy single-pivot: each group anchors on the first unvisited photo; non-transitive by design.
        for (var i = 0; i < withHash.Count; i++)
        {
            if (visited.Contains(withHash[i].Id)) continue;

            var group = new List<PhotoRecord> { withHash[i] };
            visited.Add(withHash[i].Id);

            for (var j = i + 1; j < withHash.Count; j++)
            {
                if (visited.Contains(withHash[j].Id)) continue;
                if (!IsWithinTimeWindow(withHash[i], withHash[j])) continue;

                var distance = PerceptualHasher.HammingDistance(
                    withHash[i].PerceptualHash!, withHash[j].PerceptualHash!);

                if (distance <= maxHammingDistance)
                {
                    group.Add(withHash[j]);
                    visited.Add(withHash[j].Id);
                }
            }

            if (group.Count > 1)
                groups.Add(group);
        }

        return groups;
    }

    private static bool IsWithinTimeWindow(PhotoRecord a, PhotoRecord b)
    {
        if (!a.DateTaken.HasValue && !b.DateTaken.HasValue) return true;
        if (!a.DateTaken.HasValue || !b.DateTaken.HasValue) return false;
        return Math.Abs((a.DateTaken.Value - b.DateTaken.Value).TotalHours) <= TimeWindow.TotalHours;
    }
}
