using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.Core.Configuration;
using SnapStack.Core.Models;
using SnapStack.Core.Pipeline;
using SnapStack.Data;
using SnapStack.Data.Repositories;

namespace SnapStack.Deduplicate.Tests;

public class DeduplicateStepTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly SnapStackDbContext _db;
    private readonly ServiceProvider _serviceProvider;

    public DeduplicateStepTests()
    {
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
        _db.Photos.AddRange(photo1, photo2);
        await _db.SaveChangesAsync();

        var step = new DeduplicateStep();
        await step.ExecuteAsync(CreateContext(), CancellationToken.None);

        var photos = await _db.Photos.ToListAsync();
        Assert.All(photos, p => Assert.Equal(PhotoStatus.Deduplicated, p.Status));
        Assert.All(photos, p => Assert.NotNull(p.DuplicateGroupId));
        Assert.Single(photos, p => p.IsPreferred);
        Assert.Equal("a.jpg", photos.Single(p => p.IsPreferred).FileName);
    }

    [Fact]
    public async Task ExecuteAsync_NoDuplicates_StillUpdatesStatus()
    {
        var photo = CreatePhoto("solo.jpg", hash: "unique", fileSize: 100_000);
        _db.Photos.Add(photo);
        await _db.SaveChangesAsync();

        var step = new DeduplicateStep();
        await step.ExecuteAsync(CreateContext(), CancellationToken.None);

        var updated = await _db.Photos.FindAsync(photo.Id);
        Assert.Equal(PhotoStatus.Deduplicated, updated!.Status);
        Assert.Null(updated.DuplicateGroupId);
    }

    [Fact]
    public async Task ExecuteAsync_SkipsNonOrganizedPhotos()
    {
        var photo = CreatePhoto("imported.jpg", hash: "hash1", fileSize: 100_000);
        photo.Status = PhotoStatus.Imported;
        _db.Photos.Add(photo);
        await _db.SaveChangesAsync();

        var step = new DeduplicateStep();
        await step.ExecuteAsync(CreateContext(), CancellationToken.None);

        var result = await _db.Photos.FindAsync(photo.Id);
        Assert.Equal(PhotoStatus.Imported, result!.Status);
    }

    private static PhotoRecord CreatePhoto(string fileName, string hash, long fileSize) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = $"/test/{fileName}",
        FileName = fileName,
        FileHash = hash,
        FileSize = fileSize,
        Status = PhotoStatus.Organized
    };

    private PipelineContext CreateContext() => new()
    {
        Options = new SnapStackOptions { DatabasePath = ":memory:" },
        Services = _serviceProvider
    };

    public void Dispose()
    {
        _serviceProvider.Dispose();
        _db.Dispose();
        _connection.Dispose();
    }
}
