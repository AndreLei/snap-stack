using SnapStack.Core.Models;
using SnapStack.Deduplicate.Detection;

namespace SnapStack.Deduplicate.Tests.Detection;

public class DuplicateDetectorTests
{
    private static readonly DateTime BaseTime = new(2024, 3, 15, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void FindExactDuplicates_GroupsByFileHash()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "abc123", perceptualHash: null),
            CreatePhoto("b.jpg", hash: "abc123", perceptualHash: null),
            CreatePhoto("c.jpg", hash: "def456", perceptualHash: null)
        };

        var groups = DuplicateDetector.FindExactDuplicates(photos);

        Assert.Single(groups);
        Assert.Equal(2, groups[0].Count);
    }

    [Fact]
    public void FindExactDuplicates_NoDuplicates_ReturnsEmpty()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: null),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: null)
        };

        Assert.Empty(DuplicateDetector.FindExactDuplicates(photos));
    }

    [Fact]
    public void FindNearDuplicates_GroupsBySimilarPerceptualHash()
    {
        // a and b differ by 2 bits; c is the bitwise inverse of a.
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: 0x0, dateTakenUtc: BaseTime),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: 0x3, dateTakenUtc: BaseTime.AddMinutes(30)),
            CreatePhoto("c.jpg", hash: "ccc", perceptualHash: -1, dateTakenUtc: BaseTime.AddMinutes(15))
        };

        var groups = DuplicateDetector.FindNearDuplicates(photos, maxHammingDistance: 10);

        Assert.Single(groups);
        Assert.Equal(["a.jpg", "b.jpg"], groups[0].Select(p => p.FileName).Order());
    }

    [Fact]
    public void FindNearDuplicates_DifferentTimeWindows_NotGrouped()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: 0, dateTakenUtc: BaseTime),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: 0, dateTakenUtc: BaseTime.AddDays(1))
        };

        Assert.Empty(DuplicateDetector.FindNearDuplicates(photos, maxHammingDistance: 10));
    }

    [Fact]
    public void FindNearDuplicates_UnsortedInput_StillFindsPairsInsideWindow()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("late.jpg", hash: "a", perceptualHash: 0, dateTakenUtc: BaseTime.AddMinutes(50)),
            CreatePhoto("other.jpg", hash: "b", perceptualHash: -1, dateTakenUtc: BaseTime.AddDays(-3)),
            CreatePhoto("early.jpg", hash: "c", perceptualHash: 1, dateTakenUtc: BaseTime)
        };

        var group = Assert.Single(DuplicateDetector.FindNearDuplicates(photos, maxHammingDistance: 10));

        Assert.Equal(["early.jpg", "late.jpg"], group.Select(p => p.FileName).Order());
    }

    [Fact]
    public void FindNearDuplicates_SkipsPhotosWithoutPerceptualHash()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: null, dateTakenUtc: BaseTime),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: null, dateTakenUtc: BaseTime)
        };

        Assert.Empty(DuplicateDetector.FindNearDuplicates(photos, maxHammingDistance: 10));
    }

    [Fact]
    public void FindNearDuplicates_BothNullDateTaken_AreCompared()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: 0, dateTakenUtc: null),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: 3, dateTakenUtc: null)
        };

        var groups = DuplicateDetector.FindNearDuplicates(photos, maxHammingDistance: 10);

        Assert.Single(groups);
        Assert.Equal(2, groups[0].Count);
    }

    [Fact]
    public void FindNearDuplicates_DatedAndUndated_NotCompared()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: 0, dateTakenUtc: BaseTime),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: 0, dateTakenUtc: null)
        };

        Assert.Empty(DuplicateDetector.FindNearDuplicates(photos, maxHammingDistance: 10));
    }

    [Fact]
    public void FindNearDuplicates_ManyPhotos_CompletesQuickly()
    {
        // 50k photos one minute apart: an O(n²) scan would be ~1.25B comparisons.
        var photos = Enumerable.Range(0, 50_000)
            .Select(i => CreatePhoto($"{i}.jpg", hash: i.ToString(), perceptualHash: i * 0x0101010101L, dateTakenUtc: BaseTime.AddMinutes(i)))
            .ToList();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        DuplicateDetector.FindNearDuplicates(photos, maxHammingDistance: 4);

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"took {watch.Elapsed}");
    }

    private static PhotoRecord CreatePhoto(string fileName, string hash, long? perceptualHash, DateTime? dateTakenUtc = null) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = $"/test/{fileName}",
        FileName = fileName,
        FileHash = hash,
        PerceptualHash = perceptualHash,
        DateTakenUtc = dateTakenUtc,
        FileSize = 100_000,
        Status = PhotoStatus.Organized
    };
}
