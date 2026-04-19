using SnapStack.Core.Models;
using SnapStack.Deduplicate.Detection;

namespace SnapStack.Deduplicate.Tests.Detection;

public class DuplicateDetectorTests
{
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

        var groups = DuplicateDetector.FindExactDuplicates(photos);

        Assert.Empty(groups);
    }

    [Fact]
    public void FindNearDuplicates_GroupsBySimilarPerceptualHash()
    {
        // These two hashes differ by 2 bits (within default threshold of 10)
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: "0000000000000000", dateTaken: new DateTime(2024, 3, 15, 10, 0, 0)),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: "0000000000000003", dateTaken: new DateTime(2024, 3, 15, 10, 30, 0)),
            CreatePhoto("c.jpg", hash: "ccc", perceptualHash: "ffffffffffffffff", dateTaken: new DateTime(2024, 3, 15, 10, 15, 0))
        };

        var groups = DuplicateDetector.FindNearDuplicates(photos, maxHammingDistance: 10);

        Assert.Single(groups);
        Assert.Equal(2, groups[0].Count);
        Assert.Contains(groups[0], p => p.FileName == "a.jpg");
        Assert.Contains(groups[0], p => p.FileName == "b.jpg");
    }

    [Fact]
    public void FindNearDuplicates_DifferentTimeWindows_NotGrouped()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: "0000000000000000", dateTaken: new DateTime(2024, 3, 15, 10, 0, 0)),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: "0000000000000000", dateTaken: new DateTime(2024, 3, 16, 10, 0, 0))
        };

        var groups = DuplicateDetector.FindNearDuplicates(photos, maxHammingDistance: 10);

        Assert.Empty(groups);
    }

    [Fact]
    public void FindNearDuplicates_SkipsPhotosWithoutPerceptualHash()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: null, dateTaken: new DateTime(2024, 3, 15, 10, 0, 0)),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: null, dateTaken: new DateTime(2024, 3, 15, 10, 0, 0))
        };

        var groups = DuplicateDetector.FindNearDuplicates(photos, maxHammingDistance: 10);

        Assert.Empty(groups);
    }

    [Fact]
    public void FindNearDuplicates_BothNullDateTaken_AreCompared()
    {
        // Photos with no date are treated as within the time window
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: "0000000000000000", dateTaken: null),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: "0000000000000003", dateTaken: null)
        };

        var groups = DuplicateDetector.FindNearDuplicates(photos, maxHammingDistance: 10);

        Assert.Single(groups);
        Assert.Equal(2, groups[0].Count);
    }

    private static PhotoRecord CreatePhoto(string fileName, string hash, string? perceptualHash, DateTime? dateTaken = null) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = $"/test/{fileName}",
        FileName = fileName,
        FileHash = hash,
        PerceptualHash = perceptualHash,
        DateTaken = dateTaken,
        FileSize = 100_000,
        Status = PhotoStatus.Organized
    };
}
