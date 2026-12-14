using SnapStack.Core.Models;
using SnapStack.Deduplicate.Detection;

namespace SnapStack.Deduplicate.Tests.Detection;

public class DuplicateDetectorTests
{
    // Alternating bits: a hash with plenty of structure, as real photos have.
    private const long Busy = 0x5555555555555555;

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
    public void FindBursts_GroupsBySimilarPerceptualHash()
    {
        // a and b differ by 2 bits; c is the bitwise inverse of a.
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: Busy, dateTaken: BaseTime),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: Busy ^ 0x3, dateTaken: BaseTime.AddMinutes(30)),
            CreatePhoto("c.jpg", hash: "ccc", perceptualHash: ~Busy, dateTaken: BaseTime.AddMinutes(15))
        };

        var groups = DuplicateDetector.FindBursts(photos, maxHammingDistance: 10);

        Assert.Single(groups);
        Assert.Equal(["a.jpg", "b.jpg"], groups[0].Select(p => p.FileName).Order());
    }

    [Fact]
    public void FindBursts_DifferentTimeWindows_NotGrouped()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: 0, dateTaken: BaseTime),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: 0, dateTaken: BaseTime.AddDays(1))
        };

        Assert.Empty(DuplicateDetector.FindBursts(photos, maxHammingDistance: 10));
    }

    [Fact]
    public void FindBursts_RetakeWithinSeconds_GroupedBeyondTheNormalLimit()
    {
        // 14 bits apart: over the limit of 10, within the extra allowance for shots seconds apart.
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("first.jpg", hash: "a", perceptualHash: 0, dateTaken: BaseTime),
            CreatePhoto("retake.jpg", hash: "b", perceptualHash: 0x3FFF, dateTaken: BaseTime.AddSeconds(6)),
            CreatePhoto("later.jpg", hash: "c", perceptualHash: 0x3FFF, dateTaken: BaseTime.AddMinutes(5))
        };

        var group = Assert.Single(DuplicateDetector.FindBursts(photos, maxHammingDistance: 10));

        Assert.Equal(["first.jpg", "retake.jpg"], group.Select(p => p.FileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void FindBursts_NewCompositionWithinSeconds_NotGrouped()
    {
        // 18 bits apart: beyond even the retake allowance.
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("wide.jpg", hash: "a", perceptualHash: 0, dateTaken: BaseTime),
            CreatePhoto("zoomed.jpg", hash: "b", perceptualHash: 0x3FFFF, dateTaken: BaseTime.AddSeconds(3))
        };

        Assert.Empty(DuplicateDetector.FindBursts(photos, maxHammingDistance: 10));
    }

    [Fact]
    public void FindBursts_UnsortedInput_StillFindsPairsInsideWindow()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("late.jpg", hash: "a", perceptualHash: Busy, dateTaken: BaseTime.AddMinutes(50)),
            CreatePhoto("other.jpg", hash: "b", perceptualHash: ~Busy, dateTaken: BaseTime.AddDays(-3)),
            CreatePhoto("early.jpg", hash: "c", perceptualHash: Busy ^ 1, dateTaken: BaseTime)
        };

        var group = Assert.Single(DuplicateDetector.FindBursts(photos, maxHammingDistance: 10));

        Assert.Equal(["early.jpg", "late.jpg"], group.Select(p => p.FileName).Order());
    }

    [Fact]
    public void FindBursts_SkipsPhotosWithoutPerceptualHash()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: null, dateTaken: BaseTime),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: null, dateTaken: BaseTime)
        };

        Assert.Empty(DuplicateDetector.FindBursts(photos, maxHammingDistance: 10));
    }

    [Fact]
    public void FindBursts_UndatedPhotos_AreLeftToFindResaves()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: 0, dateTaken: BaseTime),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: 0, dateTaken: null),
            CreatePhoto("c.jpg", hash: "ccc", perceptualHash: 0, dateTaken: null)
        };

        Assert.Empty(DuplicateDetector.FindBursts(photos, maxHammingDistance: 10));
    }

    [Fact]
    public void FindResaves_SameImageYearsApartOrUndated_Grouped()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("original.jpg", hash: "a", perceptualHash: Busy, dateTaken: BaseTime, width: 4000, height: 3000),
            CreatePhoto("shared.jpg", hash: "b", perceptualHash: Busy ^ 0b0001, dateTaken: BaseTime.AddYears(2), width: 1600, height: 1200),
            CreatePhoto("undated.jpg", hash: "c", perceptualHash: Busy ^ 0b0011, dateTaken: null, width: 800, height: 600),
            CreatePhoto("other.jpg", hash: "d", perceptualHash: ~Busy, dateTaken: BaseTime, width: 4000, height: 3000)
        };

        var group = Assert.Single(DuplicateDetector.FindResaves(photos, maxHammingDistance: 4));

        Assert.Equal(["original.jpg", "shared.jpg", "undated.jpg"], group.Select(p => p.FileName).Order());
    }

    [Fact]
    public void FindResaves_HashesFurtherApartThanLimit_NotGrouped()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "a", perceptualHash: Busy, width: 4000, height: 3000),
            CreatePhoto("b.jpg", hash: "b", perceptualHash: Busy ^ 0b11111, width: 4000, height: 3000)
        };

        Assert.Empty(DuplicateDetector.FindResaves(photos, maxHammingDistance: 4));
    }

    [Fact]
    public void FindResaves_SameHashDifferentShape_NotGrouped()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("landscape.jpg", hash: "a", perceptualHash: Busy, width: 4000, height: 3000),
            CreatePhoto("landscape_small.jpg", hash: "b", perceptualHash: Busy, width: 1600, height: 1200),
            CreatePhoto("square.jpg", hash: "c", perceptualHash: Busy, width: 3000, height: 3000),
            CreatePhoto("panorama.jpg", hash: "d", perceptualHash: Busy, width: 8000, height: 2000)
        };

        var group = Assert.Single(DuplicateDetector.FindResaves(photos, maxHammingDistance: 4));

        Assert.Equal(["landscape.jpg", "landscape_small.jpg"], group.Select(p => p.FileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void FindResaves_OriginalStoredSidewaysAndUprightCopy_Grouped()
    {
        // The phone stores landscape pixels plus a rotation tag; the messenger copy has the rotation baked in.
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("original.jpg", hash: "a", perceptualHash: Busy, width: 4032, height: 3024),
            CreatePhoto("shared.jpg", hash: "b", perceptualHash: Busy, width: 1200, height: 1600)
        };

        Assert.Single(DuplicateDetector.FindResaves(photos, maxHammingDistance: 4));
    }

    [Fact]
    public void FindResaves_NearIdenticalHashesTakenMinutesApart_LeftToFindBursts()
    {
        // A series of look-alike frames (medical scan stills) must not be chained together across the series.
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("frame1.jpg", hash: "a", perceptualHash: Busy, dateTaken: BaseTime, width: 960, height: 720),
            CreatePhoto("frame2.jpg", hash: "b", perceptualHash: Busy ^ 0b0011, dateTaken: BaseTime.AddMinutes(2), width: 960, height: 720),
            CreatePhoto("frame3.jpg", hash: "c", perceptualHash: Busy ^ 0b1111, dateTaken: BaseTime.AddMinutes(4), width: 960, height: 720)
        };

        Assert.Empty(DuplicateDetector.FindResaves(photos, maxHammingDistance: 4));
    }

    [Fact]
    public void FindBursts_BlankPagesMinutesApart_NotGrouped()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("page1.jpg", hash: "a", perceptualHash: 0, dateTaken: BaseTime),
            CreatePhoto("page2.jpg", hash: "b", perceptualHash: 0, dateTaken: BaseTime.AddMinutes(3))
        };

        Assert.Empty(DuplicateDetector.FindBursts(photos, maxHammingDistance: 10));
    }

    [Fact]
    public void FindBursts_BlankFramesSecondsApart_Grouped()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("pocket1.jpg", hash: "a", perceptualHash: 0, dateTaken: BaseTime),
            CreatePhoto("pocket2.jpg", hash: "b", perceptualHash: 0, dateTaken: BaseTime.AddSeconds(2))
        };

        Assert.Single(DuplicateDetector.FindBursts(photos, maxHammingDistance: 10));
    }

    [Fact]
    public void FindResaves_BlankFramesYearsApart_NotGrouped()
    {
        // Two black frames hash to zero; that says nothing about them being the same picture.
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("pocket_2020.jpg", hash: "a", perceptualHash: 0, dateTaken: BaseTime, width: 4000, height: 3000),
            CreatePhoto("pocket_2024.jpg", hash: "b", perceptualHash: 0, dateTaken: BaseTime.AddYears(4), width: 4000, height: 3000)
        };

        Assert.Empty(DuplicateDetector.FindResaves(photos, maxHammingDistance: 4));
    }

    [Fact]
    public void FindResaves_UnknownDimensions_NotGrouped()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "a", perceptualHash: Busy),
            CreatePhoto("b.jpg", hash: "b", perceptualHash: Busy)
        };

        Assert.Empty(DuplicateDetector.FindResaves(photos, maxHammingDistance: 4));
    }

    [Fact]
    public void FindResaves_HundredThousandPhotos_CompletesInSeconds()
    {
        var random = new Random(42);
        var photos = Enumerable.Range(0, 100_000)
            .Select(i => CreatePhoto($"{i}.jpg", hash: i.ToString(), perceptualHash: random.NextInt64(), width: 4000, height: 3000))
            .ToList();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        DuplicateDetector.FindResaves(photos, maxHammingDistance: 4);

        // Generous for slow CI runners; a quadratic scan would take minutes.
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), $"took {watch.Elapsed}");
    }

    [Fact]
    public void FindBursts_ManyPhotos_CompletesQuickly()
    {
        // 50k photos one minute apart: an O(n²) scan would be ~1.25B comparisons.
        var photos = Enumerable.Range(0, 50_000)
            .Select(i => CreatePhoto($"{i}.jpg", hash: i.ToString(), perceptualHash: i * 0x0101010101L, dateTaken: BaseTime.AddMinutes(i)))
            .ToList();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        DuplicateDetector.FindBursts(photos, maxHammingDistance: 4);

        // Generous for slow CI runners; a quadratic scan would take minutes.
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), $"took {watch.Elapsed}");
    }

    private static PhotoRecord CreatePhoto(
        string fileName, string hash, long? perceptualHash, DateTime? dateTaken = null, int? width = null, int? height = null) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = $"/test/{fileName}",
        FileName = fileName,
        FileHash = hash,
        PerceptualHash = perceptualHash,
        DateTaken = dateTaken,
        FileSize = 100_000,
        Width = width,
        Height = height,
        Status = PhotoStatus.Organized
    };
}
