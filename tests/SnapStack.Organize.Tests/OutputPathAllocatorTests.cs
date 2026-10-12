namespace SnapStack.Organize.Tests;

public class OutputPathAllocatorTests
{
    [Fact]
    public void Allocate_FirstUse_ReturnsPlainPath()
    {
        var allocator = new OutputPathAllocator([]);

        Assert.Equal(Path.Combine("ES", "photo.jpg"), allocator.Allocate("ES", "photo.jpg"));
    }

    [Fact]
    public void Allocate_Collisions_AppendIncrementingSuffix()
    {
        var allocator = new OutputPathAllocator([]);

        allocator.Allocate("ES", "photo.jpg");
        var second = allocator.Allocate("ES", "photo.jpg");
        var third = allocator.Allocate("ES", "PHOTO.JPG");

        Assert.Equal(Path.Combine("ES", "photo (2).jpg"), second);
        Assert.Equal(Path.Combine("ES", "PHOTO (3).JPG"), third);
    }

    [Fact]
    public void Allocate_RespectsAlreadyUsedPaths()
    {
        var allocator = new OutputPathAllocator([Path.Combine("ES", "photo.jpg"), Path.Combine("ES", "photo (2).jpg")]);

        Assert.Equal(Path.Combine("ES", "photo (3).jpg"), allocator.Allocate("ES", "photo.jpg"));
    }

    [Fact]
    public void Allocate_SameNameDifferentAlbum_NoSuffix()
    {
        var allocator = new OutputPathAllocator([]);

        allocator.Allocate("ES", "photo.jpg");

        Assert.Equal(Path.Combine("FR", "photo.jpg"), allocator.Allocate("FR", "photo.jpg"));
    }
}
