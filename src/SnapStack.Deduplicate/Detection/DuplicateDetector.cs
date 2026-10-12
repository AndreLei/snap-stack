using SnapStack.Core.Models;
using SnapStack.Deduplicate.Hashing;

namespace SnapStack.Deduplicate.Detection;

public static class DuplicateDetector
{
    private static readonly TimeSpan TimeWindow = TimeSpan.FromHours(1);

    public static List<List<PhotoRecord>> FindExactDuplicates(IEnumerable<PhotoRecord> photos)
    {
        return photos
            .GroupBy(p => p.FileHash)
            .Where(g => g.Count() > 1)
            .Select(g => g.ToList())
            .ToList();
    }

    /// <summary>
    /// Dated photos are only compared within <see cref="TimeWindow"/> of each other (by UTC capture time);
    /// undated photos are only compared with other undated photos.
    /// </summary>
    public static List<List<PhotoRecord>> FindNearDuplicates(IEnumerable<PhotoRecord> photos, int maxHammingDistance)
    {
        var withHash = photos.Where(p => p.PerceptualHash.HasValue).ToList();

        var dated = withHash
            .Where(p => p.DateTakenUtc.HasValue)
            .OrderBy(p => p.DateTakenUtc)
            .ThenBy(p => p.OriginalPath, StringComparer.Ordinal)
            .ToList();
        var undated = withHash
            .Where(p => !p.DateTakenUtc.HasValue)
            .OrderBy(p => p.OriginalPath, StringComparer.Ordinal)
            .ToList();

        return [.. GroupGreedy(dated, maxHammingDistance, TimeWindow), .. GroupGreedy(undated, maxHammingDistance, window: null)];
    }

    // Greedy single-pivot: each group anchors on the first unvisited photo; non-transitive by design.
    // Input is time-sorted, so the inner loop stops at the window edge: O(n·k) instead of O(n²).
    private static IEnumerable<List<PhotoRecord>> GroupGreedy(List<PhotoRecord> sorted, int maxHammingDistance, TimeSpan? window)
    {
        var visited = new bool[sorted.Count];

        for (var i = 0; i < sorted.Count; i++)
        {
            if (visited[i]) continue;
            visited[i] = true;

            var pivot = sorted[i];
            var pivotHash = (ulong)pivot.PerceptualHash!.Value;
            var group = new List<PhotoRecord> { pivot };

            for (var j = i + 1; j < sorted.Count; j++)
            {
                if (window.HasValue && sorted[j].DateTakenUtc - pivot.DateTakenUtc > window) break;
                if (visited[j]) continue;

                if (PerceptualHasher.HammingDistance(pivotHash, (ulong)sorted[j].PerceptualHash!.Value) <= maxHammingDistance)
                {
                    group.Add(sorted[j]);
                    visited[j] = true;
                }
            }

            if (group.Count > 1)
                yield return group;
        }
    }
}
