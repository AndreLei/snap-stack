using SnapStack.Core.Models;
using SnapStack.Deduplicate.Detection;

namespace SnapStack.Deduplicate.Tests.Detection;

public class DuplicateResolverTests
{
    [Fact]
    public void Resolve_PrefersLargerFileSize()
    {
        var small = CreatePhoto("small.jpg", fileSize: 100_000);
        var large = CreatePhoto("large.jpg", fileSize: 500_000);

        DuplicateResolver.Resolve([small, large], DuplicateKind.Exact);

        Assert.True(large.IsPreferred);
        Assert.False(small.IsPreferred);
    }

    [Fact]
    public void Resolve_PrefersHigherResolutionOverFileSize()
    {
        var bigFile = CreatePhoto("big.jpg", fileSize: 900_000, width: 1920, height: 1080);
        var highRes = CreatePhoto("hires.jpg", fileSize: 400_000, width: 4032, height: 3024);

        DuplicateResolver.Resolve([bigFile, highRes], DuplicateKind.Similar);

        Assert.True(highRes.IsPreferred);
    }

    [Fact]
    public void Resolve_EqualSize_PrefersEarlierFilename()
    {
        var a = CreatePhoto("a_photo.jpg", fileSize: 100_000);
        var b = CreatePhoto("b_photo.jpg", fileSize: 100_000);

        DuplicateResolver.Resolve([b, a], DuplicateKind.Exact);

        Assert.True(a.IsPreferred);
        Assert.False(b.IsPreferred);
    }

    [Fact]
    public void Resolve_SinglePhoto_IsPreferred()
    {
        var photo = CreatePhoto("only.jpg", fileSize: 100_000);

        DuplicateResolver.Resolve([photo], DuplicateKind.Exact);

        Assert.True(photo.IsPreferred);
        Assert.Equal(DuplicateKind.None, photo.DuplicateKind);
    }

    [Fact]
    public void Resolve_SetsGroupIdOnAllAndReturnsIt()
    {
        var a = CreatePhoto("a.jpg", fileSize: 100_000);
        var b = CreatePhoto("b.jpg", fileSize: 200_000);

        var groupId = DuplicateResolver.Resolve([a, b], DuplicateKind.Exact);

        Assert.Equal(groupId, a.DuplicateGroupId);
        Assert.Equal(groupId, b.DuplicateGroupId);
    }

    [Fact]
    public void Resolve_MarksOnlyNonPreferredWithKind()
    {
        var keep = CreatePhoto("keep.jpg", fileSize: 200_000);
        var other = CreatePhoto("other.jpg", fileSize: 100_000);

        DuplicateResolver.Resolve([keep, other], DuplicateKind.Similar);

        Assert.Equal(DuplicateKind.None, keep.DuplicateKind);
        Assert.Equal(DuplicateKind.Similar, other.DuplicateKind);
    }

    private static PhotoRecord CreatePhoto(string fileName, long fileSize, int? width = null, int? height = null) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = $"/test/{fileName}",
        FileName = fileName,
        FileHash = Guid.NewGuid().ToString(),
        FileSize = fileSize,
        Width = width,
        Height = height,
        Status = PhotoStatus.Organized
    };
}
