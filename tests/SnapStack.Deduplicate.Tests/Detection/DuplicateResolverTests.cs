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
        var group = new List<PhotoRecord> { small, large };

        DuplicateResolver.Resolve(group);

        Assert.True(large.IsPreferred);
        Assert.False(small.IsPreferred);
    }

    [Fact]
    public void Resolve_EqualSize_PrefersEarlierFilename()
    {
        var a = CreatePhoto("a_photo.jpg", fileSize: 100_000);
        var b = CreatePhoto("b_photo.jpg", fileSize: 100_000);
        var group = new List<PhotoRecord> { b, a };

        DuplicateResolver.Resolve(group);

        Assert.True(a.IsPreferred);
        Assert.False(b.IsPreferred);
    }

    [Fact]
    public void Resolve_SinglePhoto_IsPreferred()
    {
        var photo = CreatePhoto("only.jpg", fileSize: 100_000);
        var group = new List<PhotoRecord> { photo };

        DuplicateResolver.Resolve(group);

        Assert.True(photo.IsPreferred);
    }

    [Fact]
    public void Resolve_SetsGroupIdOnAll()
    {
        var a = CreatePhoto("a.jpg", fileSize: 100_000);
        var b = CreatePhoto("b.jpg", fileSize: 200_000);
        var group = new List<PhotoRecord> { a, b };

        DuplicateResolver.Resolve(group);

        Assert.NotNull(a.DuplicateGroupId);
        Assert.Equal(a.DuplicateGroupId, b.DuplicateGroupId);
    }

    private static PhotoRecord CreatePhoto(string fileName, long fileSize) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = $"/test/{fileName}",
        FileName = fileName,
        FileHash = Guid.NewGuid().ToString(),
        FileSize = fileSize,
        Status = PhotoStatus.Organized
    };
}
