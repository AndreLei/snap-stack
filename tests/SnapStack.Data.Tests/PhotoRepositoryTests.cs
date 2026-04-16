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
    public async Task AddAsync_InsertsPhotoRecord()
    {
        var photo = CreatePhoto("photo1.jpg", "abc123");

        await _repo.AddAsync(photo);

        var result = await _repo.GetByIdAsync(photo.Id);
        Assert.NotNull(result);
        Assert.Equal("photo1.jpg", result.FileName);
    }

    [Fact]
    public async Task ExistsByHashAsync_ReturnsTrueForExistingHash()
    {
        var photo = CreatePhoto("photo1.jpg", "abc123");
        await _repo.AddAsync(photo);

        var exists = await _repo.ExistsByHashAsync("abc123");

        Assert.True(exists);
    }

    [Fact]
    public async Task ExistsByHashAsync_ReturnsFalseForMissingHash()
    {
        var exists = await _repo.ExistsByHashAsync("nonexistent");

        Assert.False(exists);
    }

    [Fact]
    public async Task GetByStatusAsync_ReturnsOnlyMatchingStatus()
    {
        var photo1 = CreatePhoto("a.jpg", "hash1");
        var photo2 = CreatePhoto("b.jpg", "hash2");
        photo2.Status = PhotoStatus.Organized;
        await _repo.AddAsync(photo1);
        await _repo.AddAsync(photo2);

        var imported = await _repo.GetByStatusAsync(PhotoStatus.Imported);

        Assert.Single(imported);
        Assert.Equal("a.jpg", imported[0].FileName);
    }

    [Fact]
    public async Task UpdateAsync_PersistsChanges()
    {
        var photo = CreatePhoto("a.jpg", "hash1");
        await _repo.AddAsync(photo);

        photo.Country = "Spain";
        photo.City = "Barcelona";
        await _repo.UpdateAsync(photo);

        var result = await _repo.GetByIdAsync(photo.Id);
        Assert.Equal("Spain", result!.Country);
        Assert.Equal("Barcelona", result.City);
    }

    [Fact]
    public async Task GetCountByStatusAsync_ReturnsCorrectCounts()
    {
        await _repo.AddAsync(CreatePhoto("a.jpg", "h1"));
        await _repo.AddAsync(CreatePhoto("b.jpg", "h2"));
        var organized = CreatePhoto("c.jpg", "h3");
        organized.Status = PhotoStatus.Organized;
        await _repo.AddAsync(organized);

        var counts = await _repo.GetCountByStatusAsync();

        Assert.Equal(2, counts[PhotoStatus.Imported]);
        Assert.Equal(1, counts[PhotoStatus.Organized]);
    }

    [Fact]
    public async Task AddRangeAsync_InsertsMultiplePhotos()
    {
        var photos = Enumerable.Range(1, 10)
            .Select(i => CreatePhoto($"photo{i}.jpg", $"hash{i}"))
            .ToList();

        await _repo.AddRangeAsync(photos);

        var count = await _repo.GetCountByStatusAsync();
        Assert.Equal(10, count[PhotoStatus.Imported]);
    }

    [Fact]
    public async Task UpdateRangeAsync_UpdatesMultiplePhotos()
    {
        var photo1 = CreatePhoto("a.jpg", "hash1");
        var photo2 = CreatePhoto("b.jpg", "hash2");
        await _repo.AddAsync(photo1);
        await _repo.AddAsync(photo2);

        photo1.Status = PhotoStatus.Organized;
        photo2.Status = PhotoStatus.Organized;
        await _repo.UpdateRangeAsync([photo1, photo2]);

        var organized = await _repo.GetByStatusAsync(PhotoStatus.Organized);
        Assert.Equal(2, organized.Count);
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
