using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;
using SnapStack.Import.Metadata;

namespace SnapStack.Import.Tests;

public class ExifMetadataReaderTests : IDisposable
{
    private readonly string _tempDir;

    public ExifMetadataReaderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"snapstack_test_{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void Read_WithExifData_ExtractsDateAndGps()
    {
        var imagePath = CreateTestImageWithExif(
            dateTime: "2024:03:15 14:30:00",
            latitude: 41.3851,
            longitude: 2.1734);

        var reader = new ExifMetadataReader();
        var metadata = reader.Read(imagePath);

        Assert.NotNull(metadata);
        Assert.Equal(new DateTime(2024, 3, 15, 14, 30, 0), metadata.DateTaken);
        Assert.NotNull(metadata.Latitude);
        Assert.NotNull(metadata.Longitude);
        Assert.InRange(metadata.Latitude!.Value, 41.38, 41.39);
        Assert.InRange(metadata.Longitude!.Value, 2.17, 2.18);
    }

    [Fact]
    public void Read_WithNoExif_ReturnsNull()
    {
        var imagePath = Path.Combine(_tempDir, "plain.jpg");
        using var image = new Image<Rgba32>(1, 1);
        image.SaveAsJpeg(imagePath);

        var reader = new ExifMetadataReader();
        var metadata = reader.Read(imagePath);

        // No EXIF date or GPS = returns null or empty metadata
        Assert.True(metadata is null || (metadata.DateTaken is null && metadata.Latitude is null));
    }

    [Fact]
    public void Read_WithOffsetTimeOriginal_ComputesUtc()
    {
        var imagePath = CreateTestImageWithExif("2024:03:15 14:30:00", 41.3851, 2.1734, offset: "+02:00");

        var metadata = new ExifMetadataReader().Read(imagePath);

        Assert.Equal(new DateTime(2024, 3, 15, 14, 30, 0), metadata!.DateTaken);
        Assert.Equal(new DateTime(2024, 3, 15, 12, 30, 0, DateTimeKind.Utc), metadata.DateTakenUtc);
    }

    [Fact]
    public void Read_WithoutOffset_LeavesUtcUnknown()
    {
        var imagePath = CreateTestImageWithExif("2024:03:15 14:30:00", 41.3851, 2.1734);

        var metadata = new ExifMetadataReader().Read(imagePath);

        Assert.Null(metadata!.DateTakenUtc);
    }

    [Fact]
    public void Read_ReadsImageDimensions()
    {
        var imagePath = Path.Combine(_tempDir, "sized.jpg");
        using (var image = new Image<Rgba32>(320, 240))
            image.SaveAsJpeg(imagePath);

        var metadata = new ExifMetadataReader().Read(imagePath);

        Assert.Equal(320, metadata!.Width);
        Assert.Equal(240, metadata.Height);
    }

    private string CreateTestImageWithExif(string dateTime, double latitude, double longitude, string? offset = null)
    {
        var imagePath = Path.Combine(_tempDir, $"exif_{Guid.NewGuid()}.jpg");
        using var image = new Image<Rgba32>(100, 100);

        var exif = image.Metadata.ExifProfile ?? new ExifProfile();
        exif.SetValue(ExifTag.DateTimeOriginal, dateTime);
        if (offset is not null)
            exif.SetValue(ExifTag.OffsetTimeOriginal, offset);

        // GPS coordinates as EXIF rational values
        exif.SetValue(ExifTag.GPSLatitude, ToExifGpsRational(latitude));
        exif.SetValue(ExifTag.GPSLatitudeRef, latitude >= 0 ? "N" : "S");
        exif.SetValue(ExifTag.GPSLongitude, ToExifGpsRational(longitude));
        exif.SetValue(ExifTag.GPSLongitudeRef, longitude >= 0 ? "E" : "W");

        image.Metadata.ExifProfile = exif;
        image.SaveAsJpeg(imagePath);
        return imagePath;
    }

    private static Rational[] ToExifGpsRational(double coordinate)
    {
        coordinate = Math.Abs(coordinate);
        var degrees = (int)coordinate;
        var minutes = (int)((coordinate - degrees) * 60);
        var seconds = (coordinate - degrees - minutes / 60.0) * 3600.0;
        return
        [
            new Rational((uint)degrees, 1),
            new Rational((uint)minutes, 1),
            new Rational((uint)(seconds * 100), 100)
        ];
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
