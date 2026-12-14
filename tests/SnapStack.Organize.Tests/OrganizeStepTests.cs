using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.Core.Configuration;
using SnapStack.Core.Geocoding;
using SnapStack.Core.Models;
using SnapStack.Core.Pipeline;
using SnapStack.Data;
using SnapStack.Data.Repositories;
using SnapStack.Organize.Grouping;

namespace SnapStack.Organize.Tests;

public class OrganizeStepTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly SnapStackDbContext _db;
    private readonly ServiceProvider _serviceProvider;

    public OrganizeStepTests()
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
        services.AddSingleton<IGroupingStrategy>(new CountryCityGroupingStrategy());
        services.AddSingleton<IReverseGeocoder>(new FakeGeocoder());
        _serviceProvider = services.BuildServiceProvider();
    }

    [Fact]
    public async Task ExecuteAsync_SetsOutputPathAndStatus()
    {
        var photo = CreatePhoto(latitude: 41.39, longitude: 2.16, dateTaken: new DateTime(2024, 3, 15));
        _db.Photos.Add(photo);
        await _db.SaveChangesAsync();

        var step = new OrganizeStep();
        await step.ExecuteAsync(CreateContext(), CancellationToken.None);

        var updated = await _db.Photos.AsNoTracking().SingleAsync(p => p.Id == photo.Id);
        Assert.Equal(PhotoStatus.Organized, updated!.Status);
        Assert.NotNull(updated.OutputPath);
        Assert.Contains("Barcelona", updated.OutputPath);
        Assert.Contains("2024-03-15", updated.OutputPath);
    }

    [Fact]
    public async Task ExecuteAsync_DatedPhoto_FileNameStartsWithCaptureTime()
    {
        var photo = CreatePhoto(latitude: null, longitude: null, dateTaken: new DateTime(2024, 3, 15, 14, 5, 9), "DSC_0412.jpg");
        _db.Photos.Add(photo);
        await _db.SaveChangesAsync();

        await new OrganizeStep().ExecuteAsync(CreateContext(), CancellationToken.None);

        var updated = await _db.Photos.AsNoTracking().SingleAsync();
        Assert.Equal("20240315_140509_DSC_0412.jpg", Path.GetFileName(updated.OutputPath));
    }

    [Fact]
    public async Task ExecuteAsync_UndatedPhoto_KeepsItsFileName()
    {
        _db.Photos.Add(CreatePhoto(latitude: null, longitude: null, dateTaken: null, "received_123.jpg"));
        await _db.SaveChangesAsync();

        await new OrganizeStep().ExecuteAsync(CreateContext(), CancellationToken.None);

        var updated = await _db.Photos.AsNoTracking().SingleAsync();
        Assert.Equal("received_123.jpg", Path.GetFileName(updated.OutputPath));
    }

    [Fact]
    public async Task ExecuteAsync_SkipsNonImportedPhotos()
    {
        var photo = CreatePhoto(latitude: 41.39, longitude: 2.16, dateTaken: new DateTime(2024, 3, 15));
        photo.Status = PhotoStatus.Organized;
        _db.Photos.Add(photo);
        await _db.SaveChangesAsync();

        var step = new OrganizeStep();
        await step.ExecuteAsync(CreateContext(), CancellationToken.None);

        var result = await _db.Photos.AsNoTracking().SingleAsync(p => p.Id == photo.Id);
        Assert.Null(result!.OutputPath);
    }

    [Fact]
    public async Task ExecuteAsync_GeocodesFillsCountryAndCity()
    {
        var photo = CreatePhoto(latitude: 41.39, longitude: 2.16, dateTaken: new DateTime(2024, 3, 15));
        _db.Photos.Add(photo);
        await _db.SaveChangesAsync();

        var step = new OrganizeStep();
        await step.ExecuteAsync(CreateContext(), CancellationToken.None);

        var updated = await _db.Photos.AsNoTracking().SingleAsync(p => p.Id == photo.Id);
        Assert.Equal("ES", updated!.Country);
        Assert.Equal("Barcelona", updated.City);
    }

    [Fact]
    public async Task ExecuteAsync_NoGpsData_SetsUnknownLocation()
    {
        var photo = CreatePhoto(latitude: null, longitude: null, dateTaken: new DateTime(2024, 3, 15));
        _db.Photos.Add(photo);
        await _db.SaveChangesAsync();

        var step = new OrganizeStep();
        await step.ExecuteAsync(CreateContext(), CancellationToken.None);

        var updated = await _db.Photos.AsNoTracking().SingleAsync(p => p.Id == photo.Id);
        Assert.Equal(PhotoStatus.Organized, updated!.Status);
        Assert.Contains("Unknown Location", updated.OutputPath!);
    }

    [Fact]
    public async Task ExecuteAsync_SameFileNameSameAlbum_GetsUniqueOutputPaths()
    {
        var date = new DateTime(2024, 3, 15);
        _db.Photos.AddRange(
            CreatePhoto(41.39, 2.16, date, "IMG_0001.jpg"),
            CreatePhoto(41.39, 2.16, date, "IMG_0001.jpg"),
            CreatePhoto(41.39, 2.16, date, "img_0001.JPG"));
        await _db.SaveChangesAsync();

        await new OrganizeStep().ExecuteAsync(CreateContext(), CancellationToken.None);

        var paths = await _db.Photos.Select(p => p.OutputPath!).ToListAsync();
        Assert.Equal(3, paths.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public async Task ExecuteAsync_AvoidsPathsFromEarlierRuns()
    {
        var date = new DateTime(2024, 3, 15);
        _db.Photos.Add(CreatePhoto(41.39, 2.16, date, "IMG_0001.jpg"));
        await _db.SaveChangesAsync();
        await new OrganizeStep().ExecuteAsync(CreateContext(), CancellationToken.None);

        var later = CreatePhoto(41.39, 2.16, date, "IMG_0001.jpg");
        _db.Photos.Add(later);
        await _db.SaveChangesAsync();
        await new OrganizeStep().ExecuteAsync(CreateContext(), CancellationToken.None);

        var result = await _db.Photos.AsNoTracking().SingleAsync(p => p.Id == later.Id);
        Assert.EndsWith("20240315_000000_IMG_0001 (2).jpg", result.OutputPath);
    }

    [Fact]
    public async Task ExecuteAsync_GeocoderThrows_PhotoStillOrganizedWithError()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IPhotoRepository>(new PhotoRepository(_db));
        services.AddSingleton<IGroupingStrategy>(new CountryCityGroupingStrategy());
        services.AddSingleton<IReverseGeocoder>(new ThrowingGeocoder());
        await using var provider = services.BuildServiceProvider();

        var photo = CreatePhoto(latitude: 41.39, longitude: 2.16, dateTaken: new DateTime(2024, 3, 15));
        _db.Photos.Add(photo);
        await _db.SaveChangesAsync();

        await new OrganizeStep().ExecuteAsync(
            new PipelineContext { Options = new SnapStackOptions { DatabasePath = ":memory:" }, Services = provider },
            CancellationToken.None);

        var updated = await _db.Photos.AsNoTracking().SingleAsync(p => p.Id == photo.Id);
        Assert.Equal(PhotoStatus.Organized, updated.Status);
        Assert.Contains("Unknown Location", updated.OutputPath);
        Assert.NotNull(updated.LastError);
    }

    private static PhotoRecord CreatePhoto(double? latitude, double? longitude, DateTime? dateTaken, string fileName = "photo.jpg") => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = $"/test/{Guid.NewGuid()}/{fileName}",
        FileName = fileName,
        FileHash = Guid.NewGuid().ToString(),
        Latitude = latitude,
        Longitude = longitude,
        DateTaken = dateTaken,
        Status = PhotoStatus.Imported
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

    private class ThrowingGeocoder : IReverseGeocoder
    {
        public (string City, string CountryCode)? Lookup(double latitude, double longitude)
            => throw new InvalidOperationException("geocoder broken");
    }

    private class FakeGeocoder : IReverseGeocoder
    {
        public (string City, string CountryCode)? Lookup(double latitude, double longitude)
            => ("Barcelona", "ES");
    }
}
