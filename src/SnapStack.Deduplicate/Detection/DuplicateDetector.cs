using SnapStack.Core.Models;
using SnapStack.Deduplicate.Hashing;

namespace SnapStack.Deduplicate.Detection;

public static class DuplicateDetector
{
    private static readonly TimeSpan BurstWindow = TimeSpan.FromHours(1);

    // Shots fired within seconds of each other are retakes of one scene even when the framing drifted a little.
    // On real phone photos taken within 10 s, pairs up to 16 bits apart (limit 10) were all the same scene;
    // beyond that they were deliberate new compositions (zoomed in, next page of a notebook).
    private static readonly TimeSpan RetakeWindow = TimeSpan.FromSeconds(10);
    private const double RetakeLimitFactor = 1.6;

    // Copies of one image (resized, recompressed, re-shared) keep their shape; photos that merely hash alike rarely do.
    private const double AspectRatioTolerance = 0.02;

    public static List<List<PhotoRecord>> FindExactDuplicates(IEnumerable<PhotoRecord> photos)
    {
        return photos
            .GroupBy(p => p.FileHash)
            .Where(g => g.Count() > 1)
            .Select(g => g.ToList())
            .ToList();
    }

    /// <summary>
    /// Finds copies of the same image across dates: a messenger or edited copy often carries the time it was
    /// shared, or none at all. Because time cannot confirm the match, the hashes must be nearly identical
    /// (<paramref name="maxHammingDistance"/> should be small), distinctive enough to mean something, and the
    /// shapes must agree. Photos taken within <see cref="BurstWindow"/> of each other are not linked here:
    /// <see cref="FindBursts"/> judges those, and it does not chain. Linking them here as well strung a series
    /// of 25 different medical scan frames into one group with a single keeper.
    /// </summary>
    public static List<List<PhotoRecord>> FindResaves(IEnumerable<PhotoRecord> photos, int maxHammingDistance)
    {
        var candidates = photos
            .Where(p => p.PerceptualHash.HasValue && AspectRatio(p).HasValue)
            .Where(p => PerceptualHasher.IsDistinctive((ulong)p.PerceptualHash!.Value))
            .ToList();
        var byHash = Enumerable.Range(0, candidates.Count)
            .GroupBy(i => (ulong)candidates[i].PerceptualHash!.Value)
            .Select(g => (Hash: g.Key, Photos: g.ToArray()))
            .ToArray();

        var sets = new DisjointSets(candidates.Count);
        foreach (var (_, sameHash) in byHash)
            LinkCopies(candidates, sameHash, sameHash, sets);

        // Comparing every pair is 5 billion comparisons at 100k photos. Instead the 64 bits are cut into
        // (distance + 1) bands: two hashes that differ in at most `distance` bits must agree exactly on at least
        // one band, so only hashes sharing a band value need comparing, and no match can be missed.
        var bands = maxHammingDistance + 1;
        for (var band = 0; band < bands; band++)
        {
            var shift = band * 64 / bands;
            var bits = (band + 1) * 64 / bands - shift;
            var mask = bits == 64 ? ulong.MaxValue : (1UL << bits) - 1;

            foreach (var bucket in byHash.GroupBy(h => (h.Hash >> shift) & mask))
            {
                var members = bucket.ToArray();
                for (var x = 0; x < members.Length; x++)
                    for (var y = x + 1; y < members.Length; y++)
                        if (PerceptualHasher.HammingDistance(members[x].Hash, members[y].Hash) <= maxHammingDistance)
                            LinkCopies(candidates, members[x].Photos, members[y].Photos, sets);
            }
        }

        return sets.Groups(minSize: 2)
            .Select(group => group.Select(i => candidates[i]).ToList())
            .ToList();
    }

    private static void LinkCopies(List<PhotoRecord> photos, int[] first, int[] second, DisjointSets sets)
    {
        foreach (var i in first)
            foreach (var j in second)
                if (i != j && TakenFarApart(photos[i], photos[j]) && SameShape(photos[i], photos[j]))
                    sets.Union(i, j);
    }

    private static bool TakenFarApart(PhotoRecord a, PhotoRecord b)
        => a.DateTaken is null || b.DateTaken is null || (a.DateTaken.Value - b.DateTaken.Value).Duration() > BurstWindow;

    private static bool SameShape(PhotoRecord a, PhotoRecord b)
    {
        var (ratioA, ratioB) = (AspectRatio(a)!.Value, AspectRatio(b)!.Value);
        return Math.Max(ratioA, ratioB) <= Math.Min(ratioA, ratioB) * (1 + AspectRatioTolerance);
    }

    /// <summary>
    /// Finds shots of the same scene taken within <see cref="BurstWindow"/> of each other; the hash limit is
    /// looser for shots within <see cref="RetakeWindow"/>. Times are compared on the local clock: nearly every
    /// camera photo carries it in EXIF, while the UTC time needs a Takeout sidecar that many photos lack, and
    /// mixing the two put shots taken a second apart two hours apart.
    /// Undated photos are left to <see cref="FindResaves"/>: without a time there is no burst to speak of.
    /// </summary>
    public static List<List<PhotoRecord>> FindBursts(IEnumerable<PhotoRecord> photos, int maxHammingDistance)
    {
        var sorted = photos
            .Where(p => p.PerceptualHash.HasValue && p.DateTaken.HasValue)
            .OrderBy(p => p.DateTaken)
            .ThenBy(p => p.OriginalPath, StringComparer.Ordinal)
            .ToList();

        return GroupGreedy(sorted, maxHammingDistance).ToList();
    }

    // Greedy single-pivot: each group anchors on the first unvisited photo; non-transitive by design, so a slowly
    // changing series does not chain into one group. Input is time-sorted, so the inner loop stops at the window
    // edge: O(n·k) instead of O(n²).
    private static IEnumerable<List<PhotoRecord>> GroupGreedy(List<PhotoRecord> sorted, int maxHammingDistance)
    {
        var visited = new bool[sorted.Count];

        for (var i = 0; i < sorted.Count; i++)
        {
            if (visited[i]) continue;
            visited[i] = true;

            var pivot = sorted[i];
            var pivotHash = (ulong)pivot.PerceptualHash!.Value;
            var group = new List<PhotoRecord> { pivot };

            // A hash without structure (a sheet of paper, a black frame) matches every other such hash, so it
            // only counts as evidence for shots seconds apart: two documents photographed minutes apart are
            // two documents.
            var window = PerceptualHasher.IsDistinctive(pivotHash) ? BurstWindow : RetakeWindow;

            for (var j = i + 1; j < sorted.Count; j++)
            {
                var gap = sorted[j].DateTaken!.Value - pivot.DateTaken!.Value;
                if (gap > window) break;
                if (visited[j]) continue;

                var limit = gap <= RetakeWindow ? (int)(maxHammingDistance * RetakeLimitFactor) : maxHammingDistance;
                if (PerceptualHasher.HammingDistance(pivotHash, (ulong)sorted[j].PerceptualHash!.Value) <= limit)
                {
                    group.Add(sorted[j]);
                    visited[j] = true;
                }
            }

            if (group.Count > 1)
                yield return group;
        }
    }

    // Long side over short side: the stored dimensions ignore the EXIF rotation tag (the hash does not), so a
    // phone original stored sideways and its upright messenger copy must still count as the same shape.
    private static double? AspectRatio(PhotoRecord photo)
        => photo.Width > 0 && photo.Height > 0
            ? (double)Math.Max(photo.Width.Value, photo.Height.Value) / Math.Min(photo.Width.Value, photo.Height.Value)
            : null;
}
