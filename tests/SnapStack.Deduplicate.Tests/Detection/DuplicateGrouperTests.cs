using SnapStack.Core.Models;
using SnapStack.Deduplicate.Detection;

namespace SnapStack.Deduplicate.Tests.Detection;

public class DuplicateGrouperTests
{
    private const long Busy = 0x5555555555555555;

    private static readonly DateTime BaseTime = new(2024, 3, 15, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Assign_ExactCopies_MarkedExact()
    {
        var original = CreatePhoto("a.jpg", fileHash: "same", perceptualHash: 0, fileSize: 200);
        var copy = CreatePhoto("b.jpg", fileHash: "same", perceptualHash: 0, fileSize: 200);

        DuplicateGrouper.Assign([original, copy], maxHammingDistance: 10);

        Assert.Equal(original.DuplicateGroupId, copy.DuplicateGroupId);
        Assert.True(original.IsPreferred);
        Assert.Equal(DuplicateKind.Exact, copy.DuplicateKind);
    }

    [Fact]
    public void Assign_SimilarPhotos_MarkedSimilarNotExact()
    {
        var burst1 = CreatePhoto("burst1.jpg", fileHash: "h1", perceptualHash: 0b0000, fileSize: 300);
        var burst2 = CreatePhoto("burst2.jpg", fileHash: "h2", perceptualHash: 0b0011, fileSize: 200);

        DuplicateGrouper.Assign([burst1, burst2], maxHammingDistance: 10);

        Assert.NotNull(burst1.DuplicateGroupId);
        Assert.Equal(burst1.DuplicateGroupId, burst2.DuplicateGroupId);
        Assert.Equal(DuplicateKind.Similar, burst2.DuplicateKind);
        Assert.Equal(DuplicateKind.None, burst1.DuplicateKind);
    }

    [Fact]
    public void Assign_ExactCopiesFollowTheirRepresentativeIntoSimilarGroup()
    {
        var original = CreatePhoto("original.jpg", fileHash: "h1", perceptualHash: 0, fileSize: 300);
        var albumCopy = CreatePhoto("album_copy.jpg", fileHash: "h1", perceptualHash: 0, fileSize: 300);
        var resaved = CreatePhoto("resaved.jpg", fileHash: "h2", perceptualHash: 1, fileSize: 100);

        DuplicateGrouper.Assign([original, albumCopy, resaved], maxHammingDistance: 10);

        Assert.Single(new[] { original, albumCopy, resaved }.Select(p => p.DuplicateGroupId).Distinct());
        Assert.Single(new[] { original, albumCopy, resaved }, p => p.IsPreferred);
        Assert.Single(new[] { original, albumCopy }, p => p.DuplicateKind == DuplicateKind.Exact);
        Assert.Equal(DuplicateKind.Similar, resaved.DuplicateKind);
    }

    [Fact]
    public void Assign_ResaveWithDifferentDate_JoinsTheBurstOfItsOriginal()
    {
        var burst1 = CreatePhoto("burst1.jpg", fileHash: "h1", perceptualHash: Busy, fileSize: 300);
        var burst2 = CreatePhoto("burst2.jpg", fileHash: "h2", perceptualHash: Busy ^ 0b0011_1111, fileSize: 200);
        var shared = CreatePhoto("shared.jpg", fileHash: "h3", perceptualHash: Busy ^ 0b0000_0001, fileSize: 100);
        shared.DateTaken = BaseTime.AddYears(1);
        foreach (var photo in new[] { burst1, burst2, shared })
            (photo.Width, photo.Height) = (4000, 3000);

        DuplicateGrouper.Assign([burst1, burst2, shared], maxHammingDistance: 10);

        Assert.Single(new[] { burst1, burst2, shared }.Select(p => p.DuplicateGroupId).Distinct());
        Assert.NotNull(shared.DuplicateGroupId);
        Assert.Single(new[] { burst1, burst2, shared }, p => p.IsPreferred);
    }

    [Fact]
    public void Assign_ThresholdZero_OnlyGroupsIdenticalHashes()
    {
        var a = CreatePhoto("a.jpg", fileHash: "h1", perceptualHash: 0b0, fileSize: 300);
        var b = CreatePhoto("b.jpg", fileHash: "h2", perceptualHash: 0b1, fileSize: 200);
        foreach (var photo in new[] { a, b })
            (photo.Width, photo.Height) = (4000, 3000);

        DuplicateGrouper.Assign([a, b], maxHammingDistance: 0);

        Assert.Null(a.DuplicateGroupId);
        Assert.Null(b.DuplicateGroupId);
    }

    [Fact]
    public void Assign_ResetsStaleGroupsFromPreviousRun()
    {
        var photo = CreatePhoto("a.jpg", fileHash: "h1", perceptualHash: 0, fileSize: 100);
        photo.DuplicateGroupId = Guid.NewGuid();
        photo.DuplicateKind = DuplicateKind.Similar;
        photo.IsPreferred = false;

        DuplicateGrouper.Assign([photo], maxHammingDistance: 10);

        Assert.Null(photo.DuplicateGroupId);
        Assert.Equal(DuplicateKind.None, photo.DuplicateKind);
        Assert.True(photo.IsPreferred);
    }

    [Fact]
    public void Assign_PhotoWithoutPerceptualHash_StillGetsExactDuplicates()
    {
        var a = CreatePhoto("a.heic", fileHash: "same", perceptualHash: null, fileSize: 100);
        var b = CreatePhoto("b.heic", fileHash: "same", perceptualHash: null, fileSize: 100);

        DuplicateGrouper.Assign([a, b], maxHammingDistance: 10);

        Assert.NotNull(a.DuplicateGroupId);
        Assert.Equal(a.DuplicateGroupId, b.DuplicateGroupId);
    }

    private static PhotoRecord CreatePhoto(string fileName, string fileHash, long? perceptualHash, long fileSize) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = $"/test/{Guid.NewGuid()}/{fileName}",
        FileName = fileName,
        FileHash = fileHash,
        PerceptualHash = perceptualHash,
        DateTaken = BaseTime,
        FileSize = fileSize,
        Status = PhotoStatus.Organized
    };
}
