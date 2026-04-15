using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.Core.Configuration;
using SnapStack.Core.Models;
using SnapStack.Core.Pipeline;
using SnapStack.Data;
using SnapStack.Data.Repositories;
using SnapStack.Import.Geocoding;
using SnapStack.Import.Metadata;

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
        services.AddSingleton<IMetadataReader>(new TakeoutJsonReader());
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
