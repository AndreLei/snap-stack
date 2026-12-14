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

        var result = new TakeoutSidecarLocator(_tempDir).Find(Path.Combine(_tempDir, imageName));

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Find_SidecarInAnotherArchivePart_ReturnsIt()
    {
        var album = Path.Combine("Takeout", "Google Photos", "Photos from 2024");
        var photoFolder = Directory.CreateDirectory(Path.Combine(_tempDir, "takeout-001", album)).FullName;
        var otherPart = Directory.CreateDirectory(Path.Combine(_tempDir, "takeout-002", album)).FullName;
        var expected = Path.Combine(otherPart, "photo.jpg.supplemental-metadata.json");
        File.WriteAllText(expected, "{}");

        var result = new TakeoutSidecarLocator(_tempDir).Find(Path.Combine(photoFolder, "photo.jpg"));

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Find_SidecarInBothParts_PrefersTheOneNextToThePhoto()
    {
        var album = Path.Combine("Takeout", "Google Photos", "Photos from 2024");
        var photoFolder = Directory.CreateDirectory(Path.Combine(_tempDir, "takeout-001", album)).FullName;
        var otherPart = Directory.CreateDirectory(Path.Combine(_tempDir, "takeout-002", album)).FullName;
        File.WriteAllText(Path.Combine(otherPart, "photo.jpg.json"), "{}");
        var expected = Path.Combine(photoFolder, "photo.jpg.json");
        File.WriteAllText(expected, "{}");

        Assert.Equal(expected, new TakeoutSidecarLocator(_tempDir).Find(Path.Combine(photoFolder, "photo.jpg")));
    }

    [Fact]
    public void Find_SidecarInAnotherAlbumOfAnotherPart_IsNotUsed()
    {
        var photoFolder = Directory.CreateDirectory(Path.Combine(_tempDir, "takeout-001", "Takeout", "Google Photos", "Photos from 2024")).FullName;
        var otherAlbum = Directory.CreateDirectory(Path.Combine(_tempDir, "takeout-002", "Takeout", "Google Photos", "Photos from 2023")).FullName;
        File.WriteAllText(Path.Combine(otherAlbum, "photo.jpg.json"), "{}");

        Assert.Null(new TakeoutSidecarLocator(_tempDir).Find(Path.Combine(photoFolder, "photo.jpg")));
    }

    [Fact]
    public void Find_ExportExtractedStraightIntoInput_DoesNotSearchFoldersBesideTheInput()
    {
        var album = Path.Combine("Takeout", "Google Photos", "Photos from 2024");
        var input = Path.Combine(_tempDir, "input");
        var photoFolder = Directory.CreateDirectory(Path.Combine(input, album)).FullName;
        var unrelatedExport = Directory.CreateDirectory(Path.Combine(_tempDir, "someone-elses-export", album)).FullName;
        File.WriteAllText(Path.Combine(unrelatedExport, "photo.jpg.json"), "{}");

        Assert.Null(new TakeoutSidecarLocator(input).Find(Path.Combine(photoFolder, "photo.jpg")));
    }

    [Fact]
    public void Find_TruncatedSupplementalName_ReturnsSidecar()
    {
        // Takeout cuts sidecar names to ~51 characters including ".json".
        var expected = CreateFile("IMG_20190815_123456789_HDR.jpg.supplemental-me.json");

        var result = new TakeoutSidecarLocator(_tempDir).Find(Path.Combine(_tempDir, "IMG_20190815_123456789_HDR.jpg"));

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Find_TruncatedWithDuplicateSuffix_ReturnsSidecar()
    {
        var expected = CreateFile("IMG_20190815_123456789_HDR.jpg.supplemental-me(1).json");

        var result = new TakeoutSidecarLocator(_tempDir).Find(Path.Combine(_tempDir, "IMG_20190815_123456789_HDR(1).jpg"));

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Find_PrefersExactMatchOverDuplicateSibling()
    {
        var expected = CreateFile("photo.jpg.json");
        CreateFile("photo.jpg(1).json");

        var result = new TakeoutSidecarLocator(_tempDir).Find(Path.Combine(_tempDir, "photo.jpg"));

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Find_ShortPrefixOfAnotherImage_IsNotMatched()
    {
        CreateFile("IMG_1.jpg.json");

        var result = new TakeoutSidecarLocator(_tempDir).Find(Path.Combine(_tempDir, "IMG_12.jpg"));

        Assert.Null(result);
    }

    [Fact]
    public void Find_DifferentImageWithLongCommonPrefix_IsNotMatched()
    {
        CreateFile("PXL_20230101_120000123.jpg.supplemental-metadata.json");

        var result = new TakeoutSidecarLocator(_tempDir).Find(Path.Combine(_tempDir, "PXL_20230101_120000123.MP.jpg"));

        Assert.Null(result);
    }

    [Fact]
    public void Find_NoSidecar_ReturnsNull()
    {
        CreateFile("other.jpg.json");

        Assert.Null(new TakeoutSidecarLocator(_tempDir).Find(Path.Combine(_tempDir, "photo.jpg")));
    }

    [Fact]
    public void Find_MissingDirectory_ReturnsNull()
    {
        Assert.Null(new TakeoutSidecarLocator(_tempDir).Find(Path.Combine(_tempDir, "nope", "photo.jpg")));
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
