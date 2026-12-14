using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.Core.Configuration;
using SnapStack.Core.Models;
using SnapStack.Core.Pipeline;
using SnapStack.Data;
using SnapStack.Data.Repositories;
using SnapStack.Import.Metadata;
using ImageMagick;

namespace SnapStack.Import.Tests;

public class ImportStepTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _inputDir;
    private readonly SqliteConnection _connection;
    private readonly SnapStackDbContext _db;
    private readonly ServiceProvider _serviceProvider;

    public ImportStepTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"snapstack_test_{Guid.NewGuid()}");
        _inputDir = Path.Combine(_tempDir, "input");
        Directory.CreateDirectory(_inputDir);

        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var dbOptions = new DbContextOptionsBuilder<SnapStackDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new SnapStackDbContext(dbOptions);
        _db.Database.EnsureCreated();

        var services = new ServiceCollection();
        services.AddSingleton(_db);
        services.AddSingleton<IPhotoRepository>(new PhotoRepository(_db));
        services.AddSingleton<IMetadataReader>(new TakeoutJsonReader(_inputDir));
        services.AddSingleton<IMetadataReader>(new ExifMetadataReader());
        _serviceProvider = services.BuildServiceProvider();
    }

    [Fact]
    public async Task ExecuteAsync_ImportsPhotosWithJsonMetadata()
    {
        CreateTestPhoto("vacation.jpg", """
        {
            "title": "vacation.jpg",
            "photoTakenTime": { "timestamp": "1710500000" },
            "geoData": { "latitude": 41.3851, "longitude": 2.1734 }
        }
        """);

        var step = new ImportStep();
        var context = CreateContext();

        await step.ExecuteAsync(context, CancellationToken.None);

        var photos = await _db.Photos.ToListAsync();
        Assert.Single(photos);
        Assert.Equal("vacation.jpg", photos[0].FileName);
        Assert.Equal(PhotoStatus.Imported, photos[0].Status);
        Assert.NotNull(photos[0].DateTaken);
        Assert.NotEmpty(photos[0].FileHash);
    }

    [Fact]
    public async Task ExecuteAsync_SkipsAlreadyImportedPhotos()
    {
        CreateTestPhoto("existing.jpg", null);

        var step = new ImportStep();
        var context = CreateContext();

        await step.ExecuteAsync(context, CancellationToken.None);
        var countAfterFirst = await _db.Photos.CountAsync();

        await step.ExecuteAsync(context, CancellationToken.None);
        var countAfterSecond = await _db.Photos.CountAsync();

        Assert.Equal(countAfterFirst, countAfterSecond);
    }

    [Fact]
    public async Task ExecuteAsync_ImportsMultiplePhotos()
    {
        CreateTestPhoto("a.jpg", null);
        CreateTestPhoto("b.png", null);
        CreateTestPhoto("c.jpg", null);

        var step = new ImportStep();
        var context = CreateContext();

        await step.ExecuteAsync(context, CancellationToken.None);

        var count = await _db.Photos.CountAsync();
        Assert.Equal(3, count);
    }

    [Fact]
    public async Task ExecuteAsync_IgnoresNonImageFiles()
    {
        File.WriteAllText(Path.Combine(_inputDir, "readme.txt"), "not an image");
        File.WriteAllText(Path.Combine(_inputDir, "data.json"), "{}");
        CreateTestPhoto("real.jpg", null);

        var step = new ImportStep();
        var context = CreateContext();

        await step.ExecuteAsync(context, CancellationToken.None);

        var count = await _db.Photos.CountAsync();
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task ExecuteAsync_ExactCopiesInDifferentFolders_AreAllImported()
    {
        // Takeout stores album photos twice: in "Photos from YYYY" and in the album folder.
        var bytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3 };
        Directory.CreateDirectory(Path.Combine(_inputDir, "Photos from 2024"));
        Directory.CreateDirectory(Path.Combine(_inputDir, "Trip"));
        File.WriteAllBytes(Path.Combine(_inputDir, "Photos from 2024", "IMG_1.jpg"), bytes);
        File.WriteAllBytes(Path.Combine(_inputDir, "Trip", "IMG_1.jpg"), bytes);

        await new ImportStep().ExecuteAsync(CreateContext(), CancellationToken.None);

        var photos = await _db.Photos.ToListAsync();
        Assert.Equal(2, photos.Count);
        Assert.Single(photos.Select(p => p.FileHash).Distinct());
    }

    [Fact]
    public async Task ExecuteAsync_UnreadableFile_IsSkippedAndOthersImported()
    {
        CreateTestPhoto("good.jpg", null);
        CreateTestPhoto("locked.jpg", null);

        await using (File.Open(Path.Combine(_inputDir, "locked.jpg"), FileMode.Open, FileAccess.Read, FileShare.None))
            await new ImportStep().ExecuteAsync(CreateContext(), CancellationToken.None);

        var photos = await _db.Photos.ToListAsync();
        Assert.Equal("good.jpg", Assert.Single(photos).FileName);
    }

    [Fact]
    public async Task ExecuteAsync_LockedFileIsImportedOnRerun()
    {
        CreateTestPhoto("locked.jpg", null);

        await using (File.Open(Path.Combine(_inputDir, "locked.jpg"), FileMode.Open, FileAccess.Read, FileShare.None))
            await new ImportStep().ExecuteAsync(CreateContext(), CancellationToken.None);
        await new ImportStep().ExecuteAsync(CreateContext(), CancellationToken.None);

        Assert.Equal(1, await _db.Photos.CountAsync());
    }

    [Fact]
    public async Task ExecuteAsync_ExportFolderInsideInput_IsNotImported()
    {
        File.WriteAllBytes(Path.Combine(_inputDir, "original.jpg"), [1, 2, 3]);
        var exported = Directory.CreateDirectory(Path.Combine(_inputDir, "album", "2024")).FullName;
        File.WriteAllBytes(Path.Combine(exported, "20240315_original.jpg"), [1, 2, 3]);
        File.WriteAllText(Path.Combine(_inputDir, "album", SnapStackOptions.OutputMarkerFileName), "");

        await new ImportStep().ExecuteAsync(CreateContext(), CancellationToken.None);

        Assert.Equal("original.jpg", (await _db.Photos.SingleAsync()).FileName);
    }

    [Fact]
    public async Task ExecuteAsync_SidecarWithoutGps_FallsBackToExifGpsAndDimensions()
    {
        var imagePath = Path.Combine(_inputDir, "exif.jpg");
        using (var image = new MagickImage(MagickColors.Gray, 64, 48))
        {
            var exif = new ExifProfile();
            exif.SetValue(ExifTag.GPSLatitude, [new Rational(41, 1), new Rational(23, 1), new Rational(0, 1)]);
            exif.SetValue(ExifTag.GPSLatitudeRef, "N");
            exif.SetValue(ExifTag.GPSLongitude, [new Rational(2, 1), new Rational(10, 1), new Rational(0, 1)]);
            exif.SetValue(ExifTag.GPSLongitudeRef, "E");
            image.SetProfile(exif);
            image.Write(imagePath);
        }
        File.WriteAllText(imagePath + ".json", """{ "photoTakenTime": { "timestamp": "1710500000" }, "geoData": { "latitude": 0.0, "longitude": 0.0 } }""");

        await new ImportStep().ExecuteAsync(CreateContext(), CancellationToken.None);

        var photo = await _db.Photos.SingleAsync();
        Assert.InRange(photo.Latitude!.Value, 41.38, 41.39);
        Assert.InRange(photo.Longitude!.Value, 2.16, 2.17);
        Assert.Equal(64, photo.Width);
        Assert.Equal(new DateTime(2024, 3, 15, 10, 53, 20), photo.DateTaken);
    }

    [Fact]
    public async Task ExecuteAsync_SupplementalMetadataSidecar_IsUsed()
    {
        var imagePath = Path.Combine(_inputDir, "new.jpg");
        File.WriteAllBytes(imagePath, [0xFF, 0xD8, 0xFF, 0xE0, 9]);
        File.WriteAllText(imagePath + ".supplemental-metadata.json", """{ "photoTakenTime": { "timestamp": "1710500000" } }""");

        await new ImportStep().ExecuteAsync(CreateContext(), CancellationToken.None);

        var photo = await _db.Photos.SingleAsync();
        Assert.Equal(new DateTime(2024, 3, 15, 10, 53, 20), photo.DateTaken);
    }

    private void CreateTestPhoto(string fileName, string? jsonSidecar)
    {
        var imagePath = Path.Combine(_inputDir, fileName);
        // Minimal valid JPEG header bytes, with unique suffix to ensure distinct hashes
        var uniqueBytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }
            .Concat(System.Text.Encoding.UTF8.GetBytes(fileName))
            .ToArray();
        File.WriteAllBytes(imagePath, uniqueBytes);

        if (jsonSidecar is not null)
            File.WriteAllText(imagePath + ".json", jsonSidecar);
    }

    private PipelineContext CreateContext() => new()
    {
        Options = new SnapStackOptions
        {
            DatabasePath = ":memory:",
            InputPath = _inputDir
        },
        Services = _serviceProvider
    };

    public void Dispose()
    {
        _serviceProvider.Dispose();
        _db.Dispose();
        _connection.Dispose();
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
