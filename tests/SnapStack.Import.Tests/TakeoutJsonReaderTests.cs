using SnapStack.Import.Metadata;

namespace SnapStack.Import.Tests;

public class TakeoutJsonReaderTests : IDisposable
{
    private readonly string _tempDir;

    public TakeoutJsonReaderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"snapstack_test_{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void Read_WithValidSidecar_ExtractsMetadata()
    {
        var imagePath = Path.Combine(_tempDir, "photo.jpg");
        File.WriteAllText(imagePath, "fake image");
        File.WriteAllText(imagePath + ".json", """
        {
            "title": "photo.jpg",
            "photoTakenTime": {
                "timestamp": "1710500000"
            },
            "geoData": {
                "latitude": 41.3851,
                "longitude": 2.1734
            },
            "description": "Barcelona trip"
        }
        """);

        var reader = new TakeoutJsonReader();
        var metadata = reader.Read(imagePath);

        Assert.NotNull(metadata);
        Assert.NotNull(metadata.DateTaken);
        Assert.Equal(41.3851, metadata.Latitude);
        Assert.Equal(2.1734, metadata.Longitude);
        Assert.Equal("Barcelona trip", metadata.Description);
    }

    [Fact]
    public void Read_WithNoSidecar_ReturnsNull()
    {
        var imagePath = Path.Combine(_tempDir, "orphan.jpg");
        File.WriteAllText(imagePath, "fake image");

        var reader = new TakeoutJsonReader();
        var metadata = reader.Read(imagePath);

        Assert.Null(metadata);
    }

    [Fact]
    public void Read_WithZeroCoordinates_ReturnsNullLatLong()
    {
        var imagePath = Path.Combine(_tempDir, "nocoords.jpg");
        File.WriteAllText(imagePath, "fake image");
        File.WriteAllText(imagePath + ".json", """
        {
            "title": "nocoords.jpg",
            "photoTakenTime": { "timestamp": "1710500000" },
            "geoData": { "latitude": 0.0, "longitude": 0.0 }
        }
        """);

        var reader = new TakeoutJsonReader();
        var metadata = reader.Read(imagePath);

        Assert.NotNull(metadata);
        Assert.Null(metadata.Latitude);
        Assert.Null(metadata.Longitude);
    }

    [Fact]
    public void Read_FindsSidecarWithoutExtension()
    {
        // Some Takeout exports use "photo.json" instead of "photo.jpg.json"
        var imagePath = Path.Combine(_tempDir, "sunset.jpg");
        File.WriteAllText(imagePath, "fake image");
        File.WriteAllText(Path.Combine(_tempDir, "sunset.json"), """
        {
            "title": "sunset.jpg",
            "photoTakenTime": { "timestamp": "1710500000" },
            "geoData": { "latitude": 40.0, "longitude": -3.0 }
        }
        """);

        var reader = new TakeoutJsonReader();
        var metadata = reader.Read(imagePath);

        Assert.NotNull(metadata);
        Assert.Equal(40.0, metadata.Latitude);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
