using SnapStack.Import.Metadata;

namespace SnapStack.Import.Tests;

public class TakeoutSidecarLocatorTests : IDisposable
{
    private readonly string _tempDir;

    public TakeoutSidecarLocatorTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"snapstack_sidecar_{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);
    }

    [Theory]
    [InlineData("photo.jpg", "photo.jpg.json")]
    [InlineData("photo.jpg", "photo.json")]
    [InlineData("photo.jpg", "photo.jpg.supplemental-metadata.json")]
    [InlineData("photo(1).jpg", "photo.jpg(1).json")]
    [InlineData("photo(1).jpg", "photo.jpg.supplemental-metadata(1).json")]
    [InlineData("photo-edited.jpg", "photo.jpg.json")]
    [InlineData("PHOTO.JPG", "photo.jpg.json")]
    public void Find_KnownNamingPatterns_ReturnsSidecar(string imageName, string sidecarName)
    {
        var expected = CreateFile(sidecarName);

        var result = new TakeoutSidecarLocator().Find(Path.Combine(_tempDir, imageName));

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Find_TruncatedSupplementalName_ReturnsSidecar()
    {
        // Takeout cuts sidecar names to ~51 characters including ".json".
        var expected = CreateFile("IMG_20190815_123456789_HDR.jpg.supplemental-me.json");

        var result = new TakeoutSidecarLocator().Find(Path.Combine(_tempDir, "IMG_20190815_123456789_HDR.jpg"));

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Find_TruncatedWithDuplicateSuffix_ReturnsSidecar()
    {
        var expected = CreateFile("IMG_20190815_123456789_HDR.jpg.supplemental-me(1).json");

        var result = new TakeoutSidecarLocator().Find(Path.Combine(_tempDir, "IMG_20190815_123456789_HDR(1).jpg"));

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Find_PrefersExactMatchOverDuplicateSibling()
    {
        var expected = CreateFile("photo.jpg.json");
        CreateFile("photo.jpg(1).json");

        var result = new TakeoutSidecarLocator().Find(Path.Combine(_tempDir, "photo.jpg"));

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Find_ShortPrefixOfAnotherImage_IsNotMatched()
    {
        CreateFile("IMG_1.jpg.json");

        var result = new TakeoutSidecarLocator().Find(Path.Combine(_tempDir, "IMG_12.jpg"));

        Assert.Null(result);
    }

    [Fact]
    public void Find_DifferentImageWithLongCommonPrefix_IsNotMatched()
    {
        CreateFile("PXL_20230101_120000123.jpg.supplemental-metadata.json");

        var result = new TakeoutSidecarLocator().Find(Path.Combine(_tempDir, "PXL_20230101_120000123.MP.jpg"));

        Assert.Null(result);
    }

    [Fact]
    public void Find_NoSidecar_ReturnsNull()
    {
        CreateFile("other.jpg.json");

        Assert.Null(new TakeoutSidecarLocator().Find(Path.Combine(_tempDir, "photo.jpg")));
    }

    [Fact]
    public void Find_MissingDirectory_ReturnsNull()
    {
        Assert.Null(new TakeoutSidecarLocator().Find(Path.Combine(_tempDir, "nope", "photo.jpg")));
    }

    private string CreateFile(string name)
    {
        var path = Path.Combine(_tempDir, name);
        File.WriteAllText(path, "{}");
        return path;
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
