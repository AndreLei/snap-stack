using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SnapStack.Core.Configuration;
using SnapStack.Core.Models;
using SnapStack.Core.Pipeline;
using SnapStack.Data;
using SnapStack.Data.Repositories;

namespace SnapStack.Deduplicate.Tests;

public class DeduplicateStepTests : IDisposable
{
    private readonly string _tempDir;
    private readonly SqliteConnection _connection;
    private readonly SnapStackDbContext _db;
    private readonly ServiceProvider _serviceProvider;

    public DeduplicateStepTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"snapstack_dedup_{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);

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
        _serviceProvider = services.BuildServiceProvider();
    }

    [Fact]
    public async Task ExecuteAsync_DetectsExactDuplicates()
    {
        var photo1 = CreatePhoto("a.jpg", hash: "same_hash", fileSize: 500_000);
        var photo2 = CreatePhoto("b.jpg", hash: "same_hash", fileSize: 100_000);
        await SeedAsync(photo1, photo2);

        await RunAsync();

        var photos = await LoadAllAsync();
        Assert.All(photos, p => Assert.Equal(PhotoStatus.Deduplicated, p.Status));
        Assert.Single(photos.Select(p => p.DuplicateGroupId).Distinct());
        var preferred = Assert.Single(photos, p => p.IsPreferred);
        Assert.Equal("a.jpg", preferred.FileName);
        Assert.Equal(DuplicateKind.Exact, photos.Single(p => !p.IsPreferred).DuplicateKind);
    }

    [Fact]
    public async Task ExecuteAsync_NoDuplicates_StillUpdatesStatus()
    {
        var photo = CreatePhoto("solo.jpg", hash: "unique", fileSize: 100_000);
        await SeedAsync(photo);

        await RunAsync();

        var updated = Assert.Single(await LoadAllAsync());
        Assert.Equal(PhotoStatus.Deduplicated, updated.Status);
        Assert.Null(updated.DuplicateGroupId);
        Assert.True(updated.IsPreferred);
    }

    [Fact]
    public async Task ExecuteAsync_SkipsNonOrganizedPhotos()
    {
        var photo = CreatePhoto("imported.jpg", hash: "hash1", fileSize: 100_000);
        photo.Status = PhotoStatus.Imported;
        await SeedAsync(photo);

        await RunAsync();

        Assert.Equal(PhotoStatus.Imported, Assert.Single(await LoadAllAsync()).Status);
    }

    [Fact]
    public async Task ExecuteAsync_RealImages_ComputesAndPersistsPerceptualHash()
    {
        var photo = CreatePhoto("real.png", hash: "h1", fileSize: 100, path: CreateImage("real.png", Color.Coral));
        await SeedAsync(photo);

        await RunAsync();

        var updated = Assert.Single(await LoadAllAsync());
        Assert.NotNull(updated.PerceptualHash);
        Assert.Null(updated.LastError);
    }

    [Fact]
    public async Task ExecuteAsync_ResavedCopy_GroupedAsSimilar()
    {
        var original = CreatePhoto("original.png", hash: "h1", fileSize: 500, path: CreateImage("original.png", Color.Coral));
        var resave = CreatePhoto("resave.png", hash: "h2", fileSize: 400, path: CreateImage("resave.png", Color.Coral));
        await SeedAsync(original, resave);

        await RunAsync();

        var photos = await LoadAllAsync();
        Assert.Single(photos.Select(p => p.DuplicateGroupId).Distinct());
        Assert.Equal(DuplicateKind.Similar, photos.Single(p => p.FileName == "resave.png").DuplicateKind);
    }

    [Fact]
    public async Task ExecuteAsync_MissingFile_RecordsErrorAndStillCompletes()
    {
        var photo = CreatePhoto("gone.jpg", hash: "h1", fileSize: 100, path: Path.Combine(_tempDir, "gone.jpg"));
        await SeedAsync(photo);

        await RunAsync();

        var updated = Assert.Single(await LoadAllAsync());
        Assert.Equal(PhotoStatus.Deduplicated, updated.Status);
        Assert.Null(updated.PerceptualHash);
        Assert.StartsWith("Perceptual hash failed", updated.LastError);
    }

    [Fact]
    public async Task ExecuteAsync_LaterImport_IsComparedAgainstEarlierDeduplicatedPhotos()
    {
        await SeedAsync(CreatePhoto("first.jpg", hash: "same", fileSize: 500));
        await RunAsync();

        await SeedAsync(CreatePhoto("second.jpg", hash: "same", fileSize: 100));
        await RunAsync();

        var photos = await LoadAllAsync();
        Assert.All(photos, p => Assert.NotNull(p.DuplicateGroupId));
        Assert.Single(photos.Select(p => p.DuplicateGroupId).Distinct());
        Assert.Equal("second.jpg", photos.Single(p => p.DuplicateKind == DuplicateKind.Exact).FileName);
    }

    [Fact]
    public async Task ExecuteAsync_AlreadyHashedPhotos_AreNotRehashed()
    {
        // The file doesn't exist: rehashing would record an error.
        var photo = CreatePhoto("hashed.jpg", hash: "h1", fileSize: 100, path: Path.Combine(_tempDir, "missing.jpg"));
        photo.PerceptualHash = 42;
        await SeedAsync(photo);

        await RunAsync();

        var updated = Assert.Single(await LoadAllAsync());
        Assert.Equal(42, updated.PerceptualHash);
        Assert.Null(updated.LastError);
    }

    [Fact]
    public async Task ExecuteAsync_UsesConfiguredThreshold()
    {
        var a = CreatePhoto("a.jpg", hash: "h1", fileSize: 100);
        a.PerceptualHash = 0b0000;
        var b = CreatePhoto("b.jpg", hash: "h2", fileSize: 100);
        b.PerceptualHash = 0b0111;
        await SeedAsync(a, b);

        await RunAsync(threshold: 2);

        Assert.All(await LoadAllAsync(), p => Assert.Null(p.DuplicateGroupId));
    }

    private async Task SeedAsync(params PhotoRecord[] photos)
    {
        _db.Photos.AddRange(photos);
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
    }

    private Task RunAsync(int threshold = 10) => new DeduplicateStep().ExecuteAsync(new PipelineContext
    {
        Options = new SnapStackOptions { DatabasePath = ":memory:", SimilarityThreshold = threshold },
        Services = _serviceProvider
    }, CancellationToken.None);

    private Task<List<PhotoRecord>> LoadAllAsync() => _db.Photos.AsNoTracking().ToListAsync();

    private string CreateImage(string name, Color color)
    {
        var path = Path.Combine(_tempDir, name);
        using var image = new Image<Rgba32>(120, 80, color);
        for (var x = 0; x < 60; x++)
            for (var y = 0; y < 40; y++)
                image[x, y] = new Rgba32(10, 10, 10);
        image.SaveAsPng(path);
        return path;
    }

    private PhotoRecord CreatePhoto(string fileName, string hash, long fileSize, string? path = null) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = path ?? Path.Combine(_tempDir, "nonexistent", fileName),
        FileName = fileName,
        FileHash = hash,
        FileSize = fileSize,
        DateTakenUtc = new DateTime(2024, 3, 15, 10, 0, 0, DateTimeKind.Utc),
        Status = PhotoStatus.Organized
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
