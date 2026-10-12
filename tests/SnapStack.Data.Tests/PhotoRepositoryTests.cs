using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SnapStack.Core.Models;
using SnapStack.Data;
using SnapStack.Data.Repositories;

namespace SnapStack.Data.Tests;

public class PhotoRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly SnapStackDbContext _db;
    private readonly PhotoRepository _repo;

    public PhotoRepositoryTests()
    {
        // Use SQLite in-memory with shared cache so schema persists for the connection lifetime
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<SnapStackDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new SnapStackDbContext(options);
        _db.Database.EnsureCreated();
        _repo = new PhotoRepository(_db);
    }

    [Fact]
    public async Task AddRangeAsync_InsertsMoreThanOneBatch()
    {
        var photos = Enumerable.Range(1, 1_234)
            .Select(i => CreatePhoto($"photo{i}.jpg", $"hash{i}"))
            .ToList();

        await _repo.AddRangeAsync(photos);

        var summary = await _repo.GetSummaryAsync();
        Assert.Equal(1_234, summary.CountOf(PhotoStatus.Imported));
    }

    [Fact]
    public async Task AddRangeAsync_DoesNotLeaveEntitiesTracked()
    {
        await _repo.AddRangeAsync([CreatePhoto("a.jpg", "h1"), CreatePhoto("b.jpg", "h2")]);

        Assert.Empty(_db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task AddRangeAsync_SameHashDifferentPath_BothStored()
    {
        await _repo.AddRangeAsync([CreatePhoto("a.jpg", "same"), CreatePhoto("b.jpg", "same")]);

        Assert.Equal(2, (await _repo.GetSummaryAsync()).Total);
    }

    [Fact]
    public async Task GetByStatusAsync_ReturnsOnlyMatchingStatus()
    {
        var photo1 = CreatePhoto("a.jpg", "hash1");
        var photo2 = CreatePhoto("b.jpg", "hash2");
        photo2.Status = PhotoStatus.Organized;
        await _repo.AddRangeAsync([photo1, photo2]);

        var imported = await _repo.GetByStatusAsync(PhotoStatus.Imported);

        Assert.Single(imported);
        Assert.Equal("a.jpg", imported[0].FileName);
    }

    [Fact]
    public async Task GetByStatusesAsync_ReturnsAllRequestedStatuses()
    {
        var imported = CreatePhoto("a.jpg", "h1");
        var organized = CreatePhoto("b.jpg", "h2");
        organized.Status = PhotoStatus.Organized;
        var deduplicated = CreatePhoto("c.jpg", "h3");
        deduplicated.Status = PhotoStatus.Deduplicated;
        await _repo.AddRangeAsync([imported, organized, deduplicated]);

        var result = await _repo.GetByStatusesAsync([PhotoStatus.Organized, PhotoStatus.Deduplicated]);

        Assert.Equal(["b.jpg", "c.jpg"], result.Select(p => p.FileName).Order());
    }

    [Fact]
    public async Task UpdateRangeAsync_PersistsChangesToDetachedPhotos()
    {
        await _repo.AddRangeAsync([CreatePhoto("a.jpg", "hash1"), CreatePhoto("b.jpg", "hash2")]);

        var photos = await _repo.GetByStatusAsync(PhotoStatus.Imported);
        foreach (var photo in photos)
        {
            photo.Status = PhotoStatus.Organized;
            photo.City = "Barcelona";
        }
        await _repo.UpdateRangeAsync(photos);

        var organized = await _repo.GetByStatusAsync(PhotoStatus.Organized);
        Assert.Equal(2, organized.Count);
        Assert.All(organized, p => Assert.Equal("Barcelona", p.City));
    }

    [Fact]
    public async Task UpdateRangeAsync_WhenSameEntityAlreadyTracked_DoesNotConflict()
    {
        var photo = CreatePhoto("a.jpg", "hash1");
        _db.Photos.Add(photo);
        await _db.SaveChangesAsync();

        var detached = (await _repo.GetByStatusAsync(PhotoStatus.Imported)).Single();
        detached.City = "Paris";
        await _repo.UpdateRangeAsync([detached]);

        Assert.Equal("Paris", (await _repo.GetByStatusAsync(PhotoStatus.Imported)).Single().City);
    }

    [Fact]
    public async Task GetOriginalPathsAsync_IsCaseInsensitive()
    {
        await _repo.AddRangeAsync([CreatePhoto("Photo.jpg", "h1")]);

        var paths = await _repo.GetOriginalPathsAsync();

        Assert.Contains("/PHOTOS/photo.JPG", paths);
    }

    [Fact]
    public async Task GetOutputPathsAsync_ReturnsOnlyAssignedPaths()
    {
        var withPath = CreatePhoto("a.jpg", "h1");
        withPath.OutputPath = "ES/Barcelona/2024-03-15/a.jpg";
        await _repo.AddRangeAsync([withPath, CreatePhoto("b.jpg", "h2")]);

        var paths = await _repo.GetOutputPathsAsync();

        Assert.Equal(["ES/Barcelona/2024-03-15/a.jpg"], paths);
    }

    [Fact]
    public async Task GetSummaryAsync_CountsStatusesDuplicatesAndErrors()
    {
        var groupId = Guid.NewGuid();
        var preferred = CreatePhoto("a.jpg", "h1");
        preferred.DuplicateGroupId = groupId;
        var exact = CreatePhoto("b.jpg", "h1");
        exact.DuplicateGroupId = groupId;
        exact.DuplicateKind = DuplicateKind.Exact;
        var similar = CreatePhoto("c.jpg", "h2");
        similar.DuplicateGroupId = groupId;
        similar.DuplicateKind = DuplicateKind.Similar;
        var broken = CreatePhoto("d.jpg", "h3");
        broken.Status = PhotoStatus.Organized;
        broken.LastError = "Perceptual hash failed";
        await _repo.AddRangeAsync([preferred, exact, similar, broken]);

        var summary = await _repo.GetSummaryAsync();

        Assert.Equal(3, summary.CountOf(PhotoStatus.Imported));
        Assert.Equal(1, summary.CountOf(PhotoStatus.Organized));
        Assert.Equal(4, summary.Total);
        Assert.Equal(1, summary.DuplicateGroups);
        Assert.Equal(1, summary.ExactDuplicates);
        Assert.Equal(1, summary.SimilarDuplicates);
        Assert.Equal(1, summary.WithErrors);
    }

    private static PhotoRecord CreatePhoto(string fileName, string hash) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = $"/photos/{fileName}",
        FileName = fileName,
        FileHash = hash
    };

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
}
