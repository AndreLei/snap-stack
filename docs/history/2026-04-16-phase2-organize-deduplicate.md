# Phase 2: Organize + Deduplicate Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implement the Organize and Deduplicate pipeline layers so imported photos get sorted into albums by location/date and duplicates are detected and grouped.

**Architecture:** OrganizeStep geocodes photos (lat/long to country/city via offline GeoNames data), then computes an output path using a pluggable IGroupingStrategy. DeduplicateStep finds exact duplicates by SHA256 hash and near-duplicates by perceptual hash (dHash), groups them, and picks the best photo in each group. Both steps follow the existing IPipelineStep pattern from Phase 1.

**Tech Stack:** .NET 10, EF Core SQLite, SixLabors.ImageSharp (perceptual hashing), xUnit

---

## File Structure

### New files

**Core (shared interface):**
- `src/SnapStack.Core/Geocoding/IReverseGeocoder.cs` — moved from Import

**Organize layer:**
- `src/SnapStack.Organize/Geocoding/GeoNamesGeocoder.cs` — moved from Import
- `src/SnapStack.Organize/Geocoding/GeoNameEntry.cs` — moved from Import
- `src/SnapStack.Organize/Grouping/IGroupingStrategy.cs` — interface for album path computation
- `src/SnapStack.Organize/Grouping/CountryCityGroupingStrategy.cs` — default: Country/City/YYYY-MM-DD
- `src/SnapStack.Organize/OrganizeStep.cs` — IPipelineStep implementation

**Deduplicate layer:**
- `src/SnapStack.Deduplicate/Hashing/PerceptualHasher.cs` — difference hash computation
- `src/SnapStack.Deduplicate/Detection/DuplicateDetector.cs` — groups exact + near dupes
- `src/SnapStack.Deduplicate/Detection/DuplicateResolver.cs` — picks preferred photo per group
- `src/SnapStack.Deduplicate/DeduplicateStep.cs` — IPipelineStep implementation

**CLI commands:**
- `src/SnapStack.CLI/Commands/OrganizeCommand.cs`
- `src/SnapStack.CLI/Commands/DeduplicateCommand.cs`

**Tests:**
- `tests/SnapStack.Organize.Tests/SnapStack.Organize.Tests.csproj`
- `tests/SnapStack.Organize.Tests/Grouping/CountryCityGroupingStrategyTests.cs`
- `tests/SnapStack.Organize.Tests/OrganizeStepTests.cs`
- `tests/SnapStack.Organize.Tests/Geocoding/GeoNamesGeocoderTests.cs`
- `tests/SnapStack.Deduplicate.Tests/SnapStack.Deduplicate.Tests.csproj`
- `tests/SnapStack.Deduplicate.Tests/Hashing/PerceptualHasherTests.cs`
- `tests/SnapStack.Deduplicate.Tests/Detection/DuplicateDetectorTests.cs`
- `tests/SnapStack.Deduplicate.Tests/Detection/DuplicateResolverTests.cs`
- `tests/SnapStack.Deduplicate.Tests/DeduplicateStepTests.cs`

### Modified files

- `src/SnapStack.Data/Repositories/IPhotoRepository.cs` — add `UpdateRangeAsync`
- `src/SnapStack.Data/Repositories/PhotoRepository.cs` — implement `UpdateRangeAsync`
- `src/SnapStack.Organize/SnapStack.Organize.csproj` — add project refs + packages
- `src/SnapStack.Deduplicate/SnapStack.Deduplicate.csproj` — add project refs + packages
- `src/SnapStack.CLI/SnapStack.CLI.csproj` — add Organize + Deduplicate project refs
- `src/SnapStack.CLI/Program.cs` — register organize + deduplicate commands
- Delete: `src/SnapStack.Import/Geocoding/IReverseGeocoder.cs`
- Delete: `src/SnapStack.Import/Geocoding/GeoNamesGeocoder.cs`
- Delete: `src/SnapStack.Import/Geocoding/GeoNameEntry.cs`

### Design decisions

- **Country codes vs names:** GeoNamesGeocoder returns 2-letter ISO codes (e.g. "US"). The grouping strategy will use these codes directly in folder paths (e.g. `US/New York/2024-03-15/`). This avoids maintaining a 250-entry mapping dictionary. The strategy is pluggable, so a future implementation can map to full names.
- **Geocoding files moved:** `IReverseGeocoder` moves to Core (shared interface). `GeoNamesGeocoder` + `GeoNameEntry` move to Organize (that's where they're used — Import deferred geocoding to Organize in Phase 1).
- **Perceptual hash algorithm:** Difference hash (dHash) — resize to 9x8 grayscale, compare adjacent pixels horizontally, produces 64-bit hash stored as 16-char hex string. Simple, fast, effective for near-duplicate detection.
- **Blocking strategy:** Only compare perceptual hashes within photos taken within +/-1 hour of each other. Photos without dates are compared against all other dateless photos. This keeps comparisons manageable for ~20K photos.
- **Duplicate resolution:** Prefer highest resolution (width * height), then largest file size, then earliest filename alphabetically.

---

## Task 1: Add UpdateRangeAsync to Repository

**Files:**
- Modify: `src/SnapStack.Data/Repositories/IPhotoRepository.cs`
- Modify: `src/SnapStack.Data/Repositories/PhotoRepository.cs`
- Modify: `tests/SnapStack.Data.Tests/PhotoRepositoryTests.cs`

Both Organize and Deduplicate need to batch-update photos. Currently only single `UpdateAsync` exists.

- [ ] **Step 1: Write the failing test**

Add to `tests/SnapStack.Data.Tests/PhotoRepositoryTests.cs`:

```csharp
[Fact]
public async Task UpdateRangeAsync_UpdatesMultiplePhotos()
{
    var photo1 = CreatePhoto();
    var photo2 = CreatePhoto();
    await _repo.AddAsync(photo1);
    await _repo.AddAsync(photo2);

    photo1.Status = PhotoStatus.Organized;
    photo2.Status = PhotoStatus.Organized;
    await _repo.UpdateRangeAsync([photo1, photo2]);

    var organized = await _repo.GetByStatusAsync(PhotoStatus.Organized);
    Assert.Equal(2, organized.Count);
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/SnapStack.Data.Tests --filter UpdateRangeAsync_UpdatesMultiplePhotos -v n`
Expected: Build error — `UpdateRangeAsync` does not exist on `IPhotoRepository`

- [ ] **Step 3: Add UpdateRangeAsync to IPhotoRepository**

Add to `src/SnapStack.Data/Repositories/IPhotoRepository.cs`:

```csharp
Task UpdateRangeAsync(IEnumerable<PhotoRecord> photos, CancellationToken ct = default);
```

- [ ] **Step 4: Implement in PhotoRepository**

Add to `src/SnapStack.Data/Repositories/PhotoRepository.cs`:

```csharp
public async Task UpdateRangeAsync(IEnumerable<PhotoRecord> photos, CancellationToken ct = default)
{
    _db.Photos.UpdateRange(photos);
    await _db.SaveChangesAsync(ct);
}
```

- [ ] **Step 5: Run test to verify it passes**

Run: `dotnet test tests/SnapStack.Data.Tests --filter UpdateRangeAsync_UpdatesMultiplePhotos -v n`
Expected: PASS

- [ ] **Step 6: Run all existing tests to verify no regressions**

Run: `dotnet test -v n`
Expected: All 27 tests pass + 1 new = 28 total

- [ ] **Step 7: Commit**

```bash
git add src/SnapStack.Data/Repositories/IPhotoRepository.cs src/SnapStack.Data/Repositories/PhotoRepository.cs tests/SnapStack.Data.Tests/PhotoRepositoryTests.cs
git commit -m "feat: add UpdateRangeAsync to IPhotoRepository for batch updates"
```

---

## Task 2: Move Geocoding Files to Correct Layers

**Files:**
- Create: `src/SnapStack.Core/Geocoding/IReverseGeocoder.cs`
- Create: `src/SnapStack.Organize/Geocoding/GeoNamesGeocoder.cs`
- Create: `src/SnapStack.Organize/Geocoding/GeoNameEntry.cs`
- Delete: `src/SnapStack.Import/Geocoding/IReverseGeocoder.cs`
- Delete: `src/SnapStack.Import/Geocoding/GeoNamesGeocoder.cs`
- Delete: `src/SnapStack.Import/Geocoding/GeoNameEntry.cs`
- Modify: `src/SnapStack.Organize/SnapStack.Organize.csproj`

The geocoding types were scaffolded in Import during Phase 1 but never used there (geocoding was deferred to Organize). Move them now.

- [ ] **Step 1: Create IReverseGeocoder in Core**

Create `src/SnapStack.Core/Geocoding/IReverseGeocoder.cs`:

```csharp
namespace SnapStack.Core.Geocoding;

public interface IReverseGeocoder
{
    (string City, string CountryCode)? Lookup(double latitude, double longitude);
}
```

- [ ] **Step 2: Create GeoNameEntry in Organize**

Create `src/SnapStack.Organize/Geocoding/GeoNameEntry.cs`:

```csharp
namespace SnapStack.Organize.Geocoding;

public readonly record struct GeoNameEntry(
    string City,
    string CountryCode,
    double Latitude,
    double Longitude);
```

- [ ] **Step 3: Create GeoNamesGeocoder in Organize**

Create `src/SnapStack.Organize/Geocoding/GeoNamesGeocoder.cs`:

```csharp
using SnapStack.Core.Geocoding;

namespace SnapStack.Organize.Geocoding;

public class GeoNamesGeocoder : IReverseGeocoder
{
    private readonly GeoNameEntry[] _entries;

    private GeoNamesGeocoder(GeoNameEntry[] entries) => _entries = entries;

    public static async Task<GeoNamesGeocoder> LoadAsync(string citiesFilePath, CancellationToken ct = default)
    {
        var lines = await File.ReadAllLinesAsync(citiesFilePath, ct);
        var entries = lines
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(ParseLine)
            .Where(e => e.HasValue)
            .Select(e => e!.Value)
            .ToArray();

        return new GeoNamesGeocoder(entries);
    }

    public (string City, string CountryCode)? Lookup(double latitude, double longitude)
    {
        if (_entries.Length == 0) return null;

        var nearest = _entries[0];
        var minDist = HaversineDistance(latitude, longitude, nearest.Latitude, nearest.Longitude);

        for (var i = 1; i < _entries.Length; i++)
        {
            var dist = HaversineDistance(latitude, longitude, _entries[i].Latitude, _entries[i].Longitude);
            if (dist < minDist)
            {
                minDist = dist;
                nearest = _entries[i];
            }
        }

        return (nearest.City, nearest.CountryCode);
    }

    private static GeoNameEntry? ParseLine(string line)
    {
        var fields = line.Split('\t');
        if (fields.Length < 9) return null;

        if (!double.TryParse(fields[4], System.Globalization.CultureInfo.InvariantCulture, out var lat) ||
            !double.TryParse(fields[5], System.Globalization.CultureInfo.InvariantCulture, out var lon))
            return null;

        return new GeoNameEntry(
            City: fields[1],
            CountryCode: fields[8],
            Latitude: lat,
            Longitude: lon);
    }

    private static double HaversineDistance(double lat1, double lon1, double lat2, double lon2)
    {
        const double r = 6371.0;
        var dLat = ToRadians(lat2 - lat1);
        var dLon = ToRadians(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return r * 2.0 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;
}
```

- [ ] **Step 4: Update Organize .csproj**

Replace `src/SnapStack.Organize/SnapStack.Organize.csproj` with:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <ItemGroup>
    <ProjectReference Include="..\SnapStack.Core\SnapStack.Core.csproj" />
    <ProjectReference Include="..\SnapStack.Data\SnapStack.Data.csproj" />
  </ItemGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="10.0.6" />
  </ItemGroup>

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>

</Project>
```

- [ ] **Step 5: Delete old files from Import**

```bash
rm src/SnapStack.Import/Geocoding/IReverseGeocoder.cs
rm src/SnapStack.Import/Geocoding/GeoNamesGeocoder.cs
rm src/SnapStack.Import/Geocoding/GeoNameEntry.cs
rmdir src/SnapStack.Import/Geocoding
```

- [ ] **Step 6: Update any Import test references**

Check if any Import tests reference the geocoding namespace. If `tests/SnapStack.Import.Tests/ImportStepTests.cs` has `using SnapStack.Import.Geocoding;` — remove the unused using.

- [ ] **Step 7: Build and run all tests**

Run: `dotnet test -v n`
Expected: All 28 tests pass (geocoding was unused in Import, so no test breakage)

- [ ] **Step 8: Commit**

```bash
git add -A
git commit -m "refactor: move geocoding from Import to Core/Organize where it belongs"
```

---

## Task 3: GeoNamesGeocoder Tests

**Files:**
- Create: `tests/SnapStack.Organize.Tests/SnapStack.Organize.Tests.csproj`
- Create: `tests/SnapStack.Organize.Tests/Geocoding/GeoNamesGeocoderTests.cs`

Set up the Organize test project and verify the geocoder works correctly.

- [ ] **Step 1: Create the test project**

Create `tests/SnapStack.Organize.Tests/SnapStack.Organize.Tests.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <ItemGroup>
    <ProjectReference Include="..\..\src\SnapStack.Organize\SnapStack.Organize.csproj" />
  </ItemGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
    <PackageReference Include="xunit" Version="2.9.3" />
    <PackageReference Include="xunit.runner.visualstudio" Version="3.1.1" />
  </ItemGroup>

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <IsPackable>false</IsPackable>
  </PropertyGroup>

</Project>
```

Note: Check the existing test projects for exact package versions and match them.

- [ ] **Step 2: Add test project to solution**

```bash
dotnet sln add tests/SnapStack.Organize.Tests/SnapStack.Organize.Tests.csproj
```

- [ ] **Step 3: Write GeoNamesGeocoder tests**

Create `tests/SnapStack.Organize.Tests/Geocoding/GeoNamesGeocoderTests.cs`:

```csharp
using SnapStack.Organize.Geocoding;

namespace SnapStack.Organize.Tests.Geocoding;

public class GeoNamesGeocoderTests : IDisposable
{
    private readonly string _tempDir;

    public GeoNamesGeocoderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"snapstack_geo_test_{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task Lookup_FindsNearestCity()
    {
        // Barcelona: 41.38879, 2.15899, ES
        var filePath = CreateGeoNamesFile(
            "3128760\tBarcelona\tBarcelona\t\t41.38879\t2.15899\tP\tPPLA\tES\t\t\t\t\t\t1620343\t12\t\t\t",
            "2988507\tParis\tParis\t\t48.85341\t2.3488\tP\tPPLA\tFR\t\t\t\t\t\t2138551\t42\t\t\t"
        );

        var geocoder = await GeoNamesGeocoder.LoadAsync(filePath);

        // Point near Barcelona
        var result = geocoder.Lookup(41.39, 2.16);

        Assert.NotNull(result);
        Assert.Equal("Barcelona", result.Value.City);
        Assert.Equal("ES", result.Value.CountryCode);
    }

    [Fact]
    public async Task Lookup_EmptyFile_ReturnsNull()
    {
        var filePath = CreateGeoNamesFile();

        var geocoder = await GeoNamesGeocoder.LoadAsync(filePath);
        var result = geocoder.Lookup(41.39, 2.16);

        Assert.Null(result);
    }

    [Fact]
    public async Task Lookup_SkipsMalformedLines()
    {
        var filePath = CreateGeoNamesFile(
            "bad line with too few fields",
            "3128760\tBarcelona\tBarcelona\t\t41.38879\t2.15899\tP\tPPLA\tES\t\t\t\t\t\t1620343\t12\t\t\t"
        );

        var geocoder = await GeoNamesGeocoder.LoadAsync(filePath);
        var result = geocoder.Lookup(41.39, 2.16);

        Assert.NotNull(result);
        Assert.Equal("Barcelona", result.Value.City);
    }

    private string CreateGeoNamesFile(params string[] lines)
    {
        var filePath = Path.Combine(_tempDir, "cities.txt");
        File.WriteAllLines(filePath, lines);
        return filePath;
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests/SnapStack.Organize.Tests -v n`
Expected: 3 tests pass

- [ ] **Step 5: Commit**

```bash
git add tests/SnapStack.Organize.Tests/
git commit -m "test: add GeoNamesGeocoder tests in Organize layer"
```

---

## Task 4: IGroupingStrategy + CountryCityGroupingStrategy

**Files:**
- Create: `src/SnapStack.Organize/Grouping/IGroupingStrategy.cs`
- Create: `src/SnapStack.Organize/Grouping/CountryCityGroupingStrategy.cs`
- Create: `tests/SnapStack.Organize.Tests/Grouping/CountryCityGroupingStrategyTests.cs`

This is the core organize logic: given a PhotoRecord, compute its album output path.

- [ ] **Step 1: Write the failing tests**

Create `tests/SnapStack.Organize.Tests/Grouping/CountryCityGroupingStrategyTests.cs`:

```csharp
using SnapStack.Core.Models;
using SnapStack.Organize.Grouping;

namespace SnapStack.Organize.Tests.Grouping;

public class CountryCityGroupingStrategyTests
{
    private readonly CountryCityGroupingStrategy _strategy = new();

    [Fact]
    public void GetAlbumPath_WithAllMetadata_ReturnsCountryCityDate()
    {
        var photo = CreatePhoto(country: "ES", city: "Barcelona", dateTaken: new DateTime(2024, 3, 15));

        var path = _strategy.GetAlbumPath(photo);

        Assert.Equal(Path.Combine("ES", "Barcelona", "2024-03-15"), path);
    }

    [Fact]
    public void GetAlbumPath_NoLocation_ReturnsUnknownLocationWithDate()
    {
        var photo = CreatePhoto(country: null, city: null, dateTaken: new DateTime(2024, 3, 15));

        var path = _strategy.GetAlbumPath(photo);

        Assert.Equal(Path.Combine("Unknown Location", "2024-03-15"), path);
    }

    [Fact]
    public void GetAlbumPath_NoDate_ReturnsLocationWithUnknownDate()
    {
        var photo = CreatePhoto(country: "ES", city: "Barcelona", dateTaken: null);

        var path = _strategy.GetAlbumPath(photo);

        Assert.Equal(Path.Combine("ES", "Barcelona", "Unknown Date"), path);
    }

    [Fact]
    public void GetAlbumPath_NoMetadata_ReturnsUnsorted()
    {
        var photo = CreatePhoto(country: null, city: null, dateTaken: null);

        var path = _strategy.GetAlbumPath(photo);

        Assert.Equal("Unsorted", path);
    }

    [Fact]
    public void GetAlbumPath_HasCountryNoCity_UsesCountryWithUnknownCity()
    {
        var photo = CreatePhoto(country: "ES", city: null, dateTaken: new DateTime(2024, 3, 15));

        var path = _strategy.GetAlbumPath(photo);

        Assert.Equal(Path.Combine("ES", "Unknown City", "2024-03-15"), path);
    }

    private static PhotoRecord CreatePhoto(string? country, string? city, DateTime? dateTaken) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = "/test/photo.jpg",
        FileName = "photo.jpg",
        FileHash = Guid.NewGuid().ToString(),
        Country = country,
        City = city,
        DateTaken = dateTaken
    };
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/SnapStack.Organize.Tests --filter CountryCityGroupingStrategyTests -v n`
Expected: Build error — `IGroupingStrategy` and `CountryCityGroupingStrategy` don't exist

- [ ] **Step 3: Create IGroupingStrategy**

Create `src/SnapStack.Organize/Grouping/IGroupingStrategy.cs`:

```csharp
using SnapStack.Core.Models;

namespace SnapStack.Organize.Grouping;

public interface IGroupingStrategy
{
    string GetAlbumPath(PhotoRecord photo);
}
```

- [ ] **Step 4: Implement CountryCityGroupingStrategy**

Create `src/SnapStack.Organize/Grouping/CountryCityGroupingStrategy.cs`:

```csharp
using SnapStack.Core.Models;

namespace SnapStack.Organize.Grouping;

public class CountryCityGroupingStrategy : IGroupingStrategy
{
    public string GetAlbumPath(PhotoRecord photo)
    {
        var hasLocation = !string.IsNullOrEmpty(photo.Country) || !string.IsNullOrEmpty(photo.City);
        var hasDate = photo.DateTaken.HasValue;

        if (!hasLocation && !hasDate)
            return "Unsorted";

        var datePart = hasDate ? photo.DateTaken!.Value.ToString("yyyy-MM-dd") : "Unknown Date";

        if (!hasLocation)
            return Path.Combine("Unknown Location", datePart);

        var country = !string.IsNullOrEmpty(photo.Country) ? photo.Country : "Unknown Country";
        var city = !string.IsNullOrEmpty(photo.City) ? photo.City : "Unknown City";

        return Path.Combine(country, city, datePart);
    }
}
```

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test tests/SnapStack.Organize.Tests --filter CountryCityGroupingStrategyTests -v n`
Expected: 5 tests pass

- [ ] **Step 6: Commit**

```bash
git add src/SnapStack.Organize/Grouping/ tests/SnapStack.Organize.Tests/Grouping/CountryCityGroupingStrategyTests.cs
git commit -m "feat: add IGroupingStrategy and CountryCityGroupingStrategy"
```

---

## Task 5: OrganizeStep

**Files:**
- Create: `src/SnapStack.Organize/OrganizeStep.cs`
- Create: `tests/SnapStack.Organize.Tests/OrganizeStepTests.cs`

The pipeline step that geocodes photos and computes their output path. Does NOT move files (that's Export).

- [ ] **Step 1: Write the failing tests**

Create `tests/SnapStack.Organize.Tests/OrganizeStepTests.cs`:

```csharp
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

        var updated = await _db.Photos.FindAsync(photo.Id);
        Assert.Equal(PhotoStatus.Organized, updated!.Status);
        Assert.NotNull(updated.OutputPath);
        Assert.Contains("Barcelona", updated.OutputPath);
        Assert.Contains("2024-03-15", updated.OutputPath);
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

        var result = await _db.Photos.FindAsync(photo.Id);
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

        var updated = await _db.Photos.FindAsync(photo.Id);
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

        var updated = await _db.Photos.FindAsync(photo.Id);
        Assert.Equal(PhotoStatus.Organized, updated!.Status);
        Assert.Contains("Unknown Location", updated.OutputPath!);
    }

    private static PhotoRecord CreatePhoto(double? latitude, double? longitude, DateTime? dateTaken) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = "/test/photo.jpg",
        FileName = "photo.jpg",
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

    private class FakeGeocoder : IReverseGeocoder
    {
        public (string City, string CountryCode)? Lookup(double latitude, double longitude)
            => ("Barcelona", "ES");
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/SnapStack.Organize.Tests --filter OrganizeStepTests -v n`
Expected: Build error — `OrganizeStep` does not exist

- [ ] **Step 3: Implement OrganizeStep**

Create `src/SnapStack.Organize/OrganizeStep.cs`:

```csharp
using Microsoft.Extensions.DependencyInjection;
using SnapStack.Core.Geocoding;
using SnapStack.Core.Models;
using SnapStack.Core.Pipeline;
using SnapStack.Data.Repositories;
using SnapStack.Organize.Grouping;

namespace SnapStack.Organize;

public class OrganizeStep : IPipelineStep
{
    public string Name => "Organize";

    public async Task ExecuteAsync(PipelineContext context, CancellationToken ct)
    {
        var repo = context.Services.GetRequiredService<IPhotoRepository>();
        var strategy = context.Services.GetRequiredService<IGroupingStrategy>();
        var geocoder = context.Services.GetService<IReverseGeocoder>();

        var photos = await repo.GetByStatusAsync(PhotoStatus.Imported, ct);

        foreach (var photo in photos)
        {
            ct.ThrowIfCancellationRequested();

            if (geocoder is not null && photo.Latitude.HasValue && photo.Longitude.HasValue)
            {
                var location = geocoder.Lookup(photo.Latitude.Value, photo.Longitude.Value);
                if (location.HasValue)
                {
                    photo.Country = location.Value.CountryCode;
                    photo.City = location.Value.City;
                }
            }

            photo.OutputPath = Path.Combine(strategy.GetAlbumPath(photo), photo.FileName);
            photo.Status = PhotoStatus.Organized;
        }

        await repo.UpdateRangeAsync(photos, ct);
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests/SnapStack.Organize.Tests --filter OrganizeStepTests -v n`
Expected: 4 tests pass

- [ ] **Step 5: Run all tests**

Run: `dotnet test -v n`
Expected: All tests pass (28 + 3 geocoder + 4 organize step = 35)

- [ ] **Step 6: Commit**

```bash
git add src/SnapStack.Organize/OrganizeStep.cs tests/SnapStack.Organize.Tests/OrganizeStepTests.cs
git commit -m "feat: implement OrganizeStep with geocoding and grouping"
```

---

## Task 6: OrganizeCommand (CLI)

**Files:**
- Create: `src/SnapStack.CLI/Commands/OrganizeCommand.cs`
- Modify: `src/SnapStack.CLI/SnapStack.CLI.csproj`
- Modify: `src/SnapStack.CLI/Program.cs`

Wire up the `snap-stack organize` CLI command following the ImportCommand pattern.

- [ ] **Step 1: Add Organize project reference to CLI .csproj**

Add to the `<ItemGroup>` with ProjectReferences in `src/SnapStack.CLI/SnapStack.CLI.csproj`:

```xml
<ProjectReference Include="..\SnapStack.Organize\SnapStack.Organize.csproj" />
```

- [ ] **Step 2: Create OrganizeCommand**

Create `src/SnapStack.CLI/Commands/OrganizeCommand.cs`:

```csharp
using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.Core.Configuration;
using SnapStack.Core.Geocoding;
using SnapStack.Core.Pipeline;
using SnapStack.Data;
using SnapStack.Data.Repositories;
using SnapStack.Organize;
using SnapStack.Organize.Geocoding;
using SnapStack.Organize.Grouping;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class OrganizeCommand : AsyncCommand<OrganizeCommand.Settings>
{
    public class Settings : CommandSettings
    {
        [CommandOption("--db <PATH>")]
        [Description("Path to SQLite database file")]
        [DefaultValue("snapstack.db")]
        public string DatabasePath { get; set; } = "snapstack.db";

        [CommandOption("--geonames <PATH>")]
        [Description("Path to GeoNames cities15000.txt file")]
        public string? GeoNamesPath { get; set; }

        [CommandOption("--verbose")]
        [Description("Enable verbose logging")]
        [DefaultValue(false)]
        public bool Verbose { get; set; }
    }

    protected override async Task<int> ExecuteAsync(CommandContext commandContext, Settings settings, CancellationToken cancellationToken)
    {
        await using var services = await BuildServicesAsync(settings, cancellationToken);

        using (var scope = services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SnapStackDbContext>();
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        var options = new SnapStackOptions
        {
            DatabasePath = settings.DatabasePath,
            Verbose = settings.Verbose
        };

        var context = new PipelineContext
        {
            Options = options,
            Services = services
        };

        var step = new OrganizeStep();

        await AnsiConsole.Status()
            .StartAsync("Organizing photos...", async ctx =>
            {
                await step.ExecuteAsync(context, cancellationToken);
            });

        using var scope2 = services.CreateScope();
        var repo = scope2.ServiceProvider.GetRequiredService<IPhotoRepository>();
        var counts = await repo.GetCountByStatusAsync(cancellationToken);
        counts.TryGetValue(Core.Models.PhotoStatus.Organized, out var organized);

        AnsiConsole.MarkupLine($"[green]Organize complete.[/] {organized} photos organized.");
        return 0;
    }

    private static async Task<ServiceProvider> BuildServicesAsync(Settings settings, CancellationToken ct)
    {
        var services = new ServiceCollection();

        services.AddDbContext<SnapStackDbContext>(opts =>
            opts.UseSqlite($"Data Source={settings.DatabasePath}"));

        services.AddScoped<IPhotoRepository, PhotoRepository>();
        services.AddSingleton<IGroupingStrategy, CountryCityGroupingStrategy>();

        if (settings.GeoNamesPath is not null && File.Exists(settings.GeoNamesPath))
        {
            var geocoder = await GeoNamesGeocoder.LoadAsync(settings.GeoNamesPath, ct);
            services.AddSingleton<IReverseGeocoder>(geocoder);
        }

        return services.BuildServiceProvider();
    }
}
```

- [ ] **Step 3: Register command in Program.cs**

Add to the `config` block in `src/SnapStack.CLI/Program.cs`, after the import command registration:

```csharp
config.AddCommand<OrganizeCommand>("organize")
    .WithDescription("Organize imported photos into albums by location and date");
```

Add the using at the top if needed (it should already be covered by `using SnapStack.CLI.Commands;`).

- [ ] **Step 4: Build to verify**

Run: `dotnet build src/SnapStack.CLI -v q`
Expected: Build succeeds

- [ ] **Step 5: Run all tests**

Run: `dotnet test -v n`
Expected: All 35 tests pass

- [ ] **Step 6: Commit**

```bash
git add src/SnapStack.CLI/Commands/OrganizeCommand.cs src/SnapStack.CLI/SnapStack.CLI.csproj src/SnapStack.CLI/Program.cs
git commit -m "feat: add organize CLI command"
```

---

## Task 7: PerceptualHasher

**Files:**
- Modify: `src/SnapStack.Deduplicate/SnapStack.Deduplicate.csproj`
- Create: `src/SnapStack.Deduplicate/Hashing/PerceptualHasher.cs`
- Create: `tests/SnapStack.Deduplicate.Tests/SnapStack.Deduplicate.Tests.csproj`
- Create: `tests/SnapStack.Deduplicate.Tests/Hashing/PerceptualHasherTests.cs`

Implements difference hash (dHash): resize image to 9x8 grayscale, compare adjacent pixels horizontally to produce a 64-bit hash.

- [ ] **Step 1: Update Deduplicate .csproj**

Replace `src/SnapStack.Deduplicate/SnapStack.Deduplicate.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <ItemGroup>
    <ProjectReference Include="..\SnapStack.Core\SnapStack.Core.csproj" />
    <ProjectReference Include="..\SnapStack.Data\SnapStack.Data.csproj" />
  </ItemGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="10.0.6" />
    <PackageReference Include="SixLabors.ImageSharp" Version="3.1.12" />
  </ItemGroup>

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>

</Project>
```

- [ ] **Step 2: Create test project**

Create `tests/SnapStack.Deduplicate.Tests/SnapStack.Deduplicate.Tests.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <ItemGroup>
    <ProjectReference Include="..\..\src\SnapStack.Deduplicate\SnapStack.Deduplicate.csproj" />
  </ItemGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
    <PackageReference Include="SixLabors.ImageSharp" Version="3.1.12" />
    <PackageReference Include="xunit" Version="2.9.3" />
    <PackageReference Include="xunit.runner.visualstudio" Version="3.1.1" />
  </ItemGroup>

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <IsPackable>false</IsPackable>
  </PropertyGroup>

</Project>
```

Add to solution:

```bash
dotnet sln add tests/SnapStack.Deduplicate.Tests/SnapStack.Deduplicate.Tests.csproj
```

- [ ] **Step 3: Write PerceptualHasher tests**

Create `tests/SnapStack.Deduplicate.Tests/Hashing/PerceptualHasherTests.cs`:

```csharp
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SnapStack.Deduplicate.Hashing;

namespace SnapStack.Deduplicate.Tests.Hashing;

public class PerceptualHasherTests : IDisposable
{
    private readonly string _tempDir;

    public PerceptualHasherTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"snapstack_hash_test_{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task ComputeHashAsync_ReturnsConsistentHash()
    {
        var imagePath = CreateTestImage("test.jpg", Color.Red);

        var hash1 = await PerceptualHasher.ComputeHashAsync(imagePath);
        var hash2 = await PerceptualHasher.ComputeHashAsync(imagePath);

        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public async Task ComputeHashAsync_Returns16CharHexString()
    {
        var imagePath = CreateTestImage("test.jpg", Color.Blue);

        var hash = await PerceptualHasher.ComputeHashAsync(imagePath);

        Assert.Equal(16, hash.Length);
        Assert.True(hash.All(c => "0123456789abcdef".Contains(c)));
    }

    [Fact]
    public async Task ComputeHashAsync_IdenticalImages_SameHash()
    {
        var path1 = CreateTestImage("a.jpg", Color.Green);
        var path2 = CreateTestImage("b.jpg", Color.Green);

        var hash1 = await PerceptualHasher.ComputeHashAsync(path1);
        var hash2 = await PerceptualHasher.ComputeHashAsync(path2);

        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public async Task ComputeHashAsync_DifferentImages_DifferentHash()
    {
        var path1 = CreateSolidImage("a.jpg", Color.White);
        var path2 = CreateGradientImage("b.jpg");

        var hash1 = await PerceptualHasher.ComputeHashAsync(path1);
        var hash2 = await PerceptualHasher.ComputeHashAsync(path2);

        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public void HammingDistance_IdenticalHashes_ReturnsZero()
    {
        Assert.Equal(0, PerceptualHasher.HammingDistance("0000000000000000", "0000000000000000"));
    }

    [Fact]
    public void HammingDistance_CompletelyDifferent_Returns64()
    {
        Assert.Equal(64, PerceptualHasher.HammingDistance("0000000000000000", "ffffffffffffffff"));
    }

    private string CreateTestImage(string name, Color color)
    {
        return CreateSolidImage(name, color);
    }

    private string CreateSolidImage(string name, Color color)
    {
        var path = Path.Combine(_tempDir, name);
        using var image = new Image<Rgba32>(100, 100, color);
        image.SaveAsJpeg(path);
        return path;
    }

    private string CreateGradientImage(string name)
    {
        var path = Path.Combine(_tempDir, name);
        using var image = new Image<Rgba32>(100, 100);
        for (var x = 0; x < 100; x++)
            for (var y = 0; y < 100; y++)
                image[x, y] = new Rgba32((byte)(x * 2), (byte)(y * 2), 128);
        image.SaveAsJpeg(path);
        return path;
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
```

- [ ] **Step 4: Run tests to verify they fail**

Run: `dotnet test tests/SnapStack.Deduplicate.Tests --filter PerceptualHasherTests -v n`
Expected: Build error — `PerceptualHasher` does not exist

- [ ] **Step 5: Implement PerceptualHasher**

Create `src/SnapStack.Deduplicate/Hashing/PerceptualHasher.cs`:

```csharp
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace SnapStack.Deduplicate.Hashing;

public static class PerceptualHasher
{
    private const int HashWidth = 9;
    private const int HashHeight = 8;

    public static async Task<string> ComputeHashAsync(string imagePath, CancellationToken ct = default)
    {
        using var image = await Image.LoadAsync<Rgba32>(imagePath, ct);
        image.Mutate(x => x.Resize(HashWidth, HashHeight).Grayscale());

        ulong hash = 0;
        var bit = 0;

        for (var y = 0; y < HashHeight; y++)
        {
            for (var x = 0; x < HashWidth - 1; x++)
            {
                var left = image[x, y].R;
                var right = image[x + 1, y].R;

                if (left > right)
                    hash |= 1UL << bit;

                bit++;
            }
        }

        return hash.ToString("x16");
    }

    public static int HammingDistance(string hash1, string hash2)
    {
        var value1 = Convert.ToUInt64(hash1, 16);
        var value2 = Convert.ToUInt64(hash2, 16);
        var xor = value1 ^ value2;
        return BitOperations.PopCount(xor);
    }
}
```

Note: Add `using System.Numerics;` for `BitOperations.PopCount`.

Full using block:

```csharp
using System.Numerics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
```

- [ ] **Step 6: Run tests to verify they pass**

Run: `dotnet test tests/SnapStack.Deduplicate.Tests --filter PerceptualHasherTests -v n`
Expected: 6 tests pass

- [ ] **Step 7: Commit**

```bash
git add src/SnapStack.Deduplicate/ tests/SnapStack.Deduplicate.Tests/
git commit -m "feat: add PerceptualHasher with difference hash algorithm"
```

---

## Task 8: DuplicateDetector + DuplicateResolver

**Files:**
- Create: `src/SnapStack.Deduplicate/Detection/DuplicateDetector.cs`
- Create: `src/SnapStack.Deduplicate/Detection/DuplicateResolver.cs`
- Create: `tests/SnapStack.Deduplicate.Tests/Detection/DuplicateDetectorTests.cs`
- Create: `tests/SnapStack.Deduplicate.Tests/Detection/DuplicateResolverTests.cs`

DuplicateDetector groups photos by exact hash match and perceptual similarity. DuplicateResolver picks the best photo in each group.

- [ ] **Step 1: Write DuplicateResolver tests**

Create `tests/SnapStack.Deduplicate.Tests/Detection/DuplicateResolverTests.cs`:

```csharp
using SnapStack.Core.Models;
using SnapStack.Deduplicate.Detection;

namespace SnapStack.Deduplicate.Tests.Detection;

public class DuplicateResolverTests
{
    [Fact]
    public void Resolve_PrefersLargerFileSize()
    {
        var small = CreatePhoto("small.jpg", fileSize: 100_000);
        var large = CreatePhoto("large.jpg", fileSize: 500_000);
        var group = new List<PhotoRecord> { small, large };

        DuplicateResolver.Resolve(group);

        Assert.True(large.IsPreferred);
        Assert.False(small.IsPreferred);
    }

    [Fact]
    public void Resolve_EqualSize_PrefersEarlierFilename()
    {
        var a = CreatePhoto("a_photo.jpg", fileSize: 100_000);
        var b = CreatePhoto("b_photo.jpg", fileSize: 100_000);
        var group = new List<PhotoRecord> { b, a };

        DuplicateResolver.Resolve(group);

        Assert.True(a.IsPreferred);
        Assert.False(b.IsPreferred);
    }

    [Fact]
    public void Resolve_SinglePhoto_IsPreferred()
    {
        var photo = CreatePhoto("only.jpg", fileSize: 100_000);
        var group = new List<PhotoRecord> { photo };

        DuplicateResolver.Resolve(group);

        Assert.True(photo.IsPreferred);
    }

    [Fact]
    public void Resolve_SetsGroupIdOnAll()
    {
        var a = CreatePhoto("a.jpg", fileSize: 100_000);
        var b = CreatePhoto("b.jpg", fileSize: 200_000);
        var group = new List<PhotoRecord> { a, b };

        DuplicateResolver.Resolve(group);

        Assert.NotNull(a.DuplicateGroupId);
        Assert.Equal(a.DuplicateGroupId, b.DuplicateGroupId);
    }

    private static PhotoRecord CreatePhoto(string fileName, long fileSize) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = $"/test/{fileName}",
        FileName = fileName,
        FileHash = Guid.NewGuid().ToString(),
        FileSize = fileSize,
        Status = PhotoStatus.Organized
    };
}
```

**Important:** This requires adding a `FileSize` property to `PhotoRecord`. It's needed for duplicate resolution and should have been captured during import. Add it in this task.

- [ ] **Step 2: Write DuplicateDetector tests**

Create `tests/SnapStack.Deduplicate.Tests/Detection/DuplicateDetectorTests.cs`:

```csharp
using SnapStack.Core.Models;
using SnapStack.Deduplicate.Detection;

namespace SnapStack.Deduplicate.Tests.Detection;

public class DuplicateDetectorTests
{
    [Fact]
    public void FindExactDuplicates_GroupsByFileHash()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "abc123", perceptualHash: null),
            CreatePhoto("b.jpg", hash: "abc123", perceptualHash: null),
            CreatePhoto("c.jpg", hash: "def456", perceptualHash: null)
        };

        var groups = DuplicateDetector.FindExactDuplicates(photos);

        Assert.Single(groups);
        Assert.Equal(2, groups[0].Count);
    }

    [Fact]
    public void FindExactDuplicates_NoDuplicates_ReturnsEmpty()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: null),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: null)
        };

        var groups = DuplicateDetector.FindExactDuplicates(photos);

        Assert.Empty(groups);
    }

    [Fact]
    public void FindNearDuplicates_GroupsBySimilarPerceptualHash()
    {
        // These two hashes differ by 2 bits (within default threshold of 10)
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: "0000000000000000", dateTaken: new DateTime(2024, 3, 15, 10, 0, 0)),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: "0000000000000003", dateTaken: new DateTime(2024, 3, 15, 10, 30, 0)),
            CreatePhoto("c.jpg", hash: "ccc", perceptualHash: "ffffffffffffffff", dateTaken: new DateTime(2024, 3, 15, 10, 15, 0))
        };

        var groups = DuplicateDetector.FindNearDuplicates(photos, maxHammingDistance: 10);

        Assert.Single(groups);
        Assert.Equal(2, groups[0].Count);
        Assert.Contains(groups[0], p => p.FileName == "a.jpg");
        Assert.Contains(groups[0], p => p.FileName == "b.jpg");
    }

    [Fact]
    public void FindNearDuplicates_DifferentTimeWindows_NotGrouped()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: "0000000000000000", dateTaken: new DateTime(2024, 3, 15, 10, 0, 0)),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: "0000000000000000", dateTaken: new DateTime(2024, 3, 16, 10, 0, 0))
        };

        var groups = DuplicateDetector.FindNearDuplicates(photos, maxHammingDistance: 10);

        Assert.Empty(groups);
    }

    [Fact]
    public void FindNearDuplicates_SkipsPhotosWithoutPerceptualHash()
    {
        var photos = new List<PhotoRecord>
        {
            CreatePhoto("a.jpg", hash: "aaa", perceptualHash: null, dateTaken: new DateTime(2024, 3, 15, 10, 0, 0)),
            CreatePhoto("b.jpg", hash: "bbb", perceptualHash: null, dateTaken: new DateTime(2024, 3, 15, 10, 0, 0))
        };

        var groups = DuplicateDetector.FindNearDuplicates(photos, maxHammingDistance: 10);

        Assert.Empty(groups);
    }

    private static PhotoRecord CreatePhoto(string fileName, string hash, string? perceptualHash, DateTime? dateTaken = null) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = $"/test/{fileName}",
        FileName = fileName,
        FileHash = hash,
        PerceptualHash = perceptualHash,
        DateTaken = dateTaken,
        FileSize = 100_000,
        Status = PhotoStatus.Organized
    };
}
```

- [ ] **Step 3: Run tests to verify they fail**

Run: `dotnet test tests/SnapStack.Deduplicate.Tests --filter "DuplicateDetectorTests|DuplicateResolverTests" -v n`
Expected: Build errors — classes don't exist, `FileSize` property missing

- [ ] **Step 4: Add FileSize to PhotoRecord**

Add to `src/SnapStack.Core/Models/PhotoRecord.cs`:

```csharp
public long FileSize { get; set; }
```

- [ ] **Step 5: Implement DuplicateResolver**

Create `src/SnapStack.Deduplicate/Detection/DuplicateResolver.cs`:

```csharp
using SnapStack.Core.Models;

namespace SnapStack.Deduplicate.Detection;

public static class DuplicateResolver
{
    public static void Resolve(List<PhotoRecord> group)
    {
        var groupId = Guid.NewGuid();

        var preferred = group
            .OrderByDescending(p => p.FileSize)
            .ThenBy(p => p.FileName, StringComparer.Ordinal)
            .First();

        foreach (var photo in group)
        {
            photo.DuplicateGroupId = groupId;
            photo.IsPreferred = photo.Id == preferred.Id;
        }
    }
}
```

- [ ] **Step 6: Implement DuplicateDetector**

Create `src/SnapStack.Deduplicate/Detection/DuplicateDetector.cs`:

```csharp
using SnapStack.Core.Models;
using SnapStack.Deduplicate.Hashing;

namespace SnapStack.Deduplicate.Detection;

public static class DuplicateDetector
{
    private static readonly TimeSpan TimeWindow = TimeSpan.FromHours(1);

    public static List<List<PhotoRecord>> FindExactDuplicates(List<PhotoRecord> photos)
    {
        return photos
            .GroupBy(p => p.FileHash)
            .Where(g => g.Count() > 1)
            .Select(g => g.ToList())
            .ToList();
    }

    public static List<List<PhotoRecord>> FindNearDuplicates(List<PhotoRecord> photos, int maxHammingDistance)
    {
        var withHash = photos.Where(p => p.PerceptualHash is not null).ToList();
        if (withHash.Count == 0) return [];

        var visited = new HashSet<Guid>();
        var groups = new List<List<PhotoRecord>>();

        for (var i = 0; i < withHash.Count; i++)
        {
            if (visited.Contains(withHash[i].Id)) continue;

            var group = new List<PhotoRecord> { withHash[i] };
            visited.Add(withHash[i].Id);

            for (var j = i + 1; j < withHash.Count; j++)
            {
                if (visited.Contains(withHash[j].Id)) continue;
                if (!IsWithinTimeWindow(withHash[i], withHash[j])) continue;

                var distance = PerceptualHasher.HammingDistance(
                    withHash[i].PerceptualHash!, withHash[j].PerceptualHash!);

                if (distance <= maxHammingDistance)
                {
                    group.Add(withHash[j]);
                    visited.Add(withHash[j].Id);
                }
            }

            if (group.Count > 1)
                groups.Add(group);
        }

        return groups;
    }

    private static bool IsWithinTimeWindow(PhotoRecord a, PhotoRecord b)
    {
        if (!a.DateTaken.HasValue && !b.DateTaken.HasValue) return true;
        if (!a.DateTaken.HasValue || !b.DateTaken.HasValue) return false;
        return Math.Abs((a.DateTaken.Value - b.DateTaken.Value).TotalHours) <= TimeWindow.TotalHours;
    }
}
```

- [ ] **Step 7: Run tests to verify they pass**

Run: `dotnet test tests/SnapStack.Deduplicate.Tests --filter "DuplicateDetectorTests|DuplicateResolverTests" -v n`
Expected: 9 tests pass

- [ ] **Step 8: Run all tests — fix any FileSize-related failures in Import tests**

Run: `dotnet test -v n`

If Import tests fail because `FileSize` is now required: update `ImportStep.cs` to set `FileSize` from `new FileInfo(filePath).Length` when creating the `PhotoRecord`. Update test helpers in `ImportStepTests` if needed.

Expected: All tests pass

- [ ] **Step 9: Commit**

```bash
git add src/SnapStack.Core/Models/PhotoRecord.cs src/SnapStack.Deduplicate/Detection/ tests/SnapStack.Deduplicate.Tests/Detection/
git commit -m "feat: add DuplicateDetector and DuplicateResolver with FileSize support"
```

---

## Task 9: DeduplicateStep

**Files:**
- Create: `src/SnapStack.Deduplicate/DeduplicateStep.cs`
- Create: `tests/SnapStack.Deduplicate.Tests/DeduplicateStepTests.cs`

The pipeline step that runs both exact and perceptual duplicate detection, then resolves each group.

- [ ] **Step 1: Write the failing tests**

Create `tests/SnapStack.Deduplicate.Tests/DeduplicateStepTests.cs`:

```csharp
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
        Assert.Single(photos.Where(p => p.IsPreferred));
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
        Assert.True(updated.IsPreferred);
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
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/SnapStack.Deduplicate.Tests --filter DeduplicateStepTests -v n`
Expected: Build error — `DeduplicateStep` does not exist

- [ ] **Step 3: Implement DeduplicateStep**

Create `src/SnapStack.Deduplicate/DeduplicateStep.cs`:

```csharp
using Microsoft.Extensions.DependencyInjection;
using SnapStack.Core.Models;
using SnapStack.Core.Pipeline;
using SnapStack.Data.Repositories;
using SnapStack.Deduplicate.Detection;
using SnapStack.Deduplicate.Hashing;

namespace SnapStack.Deduplicate;

public class DeduplicateStep : IPipelineStep
{
    private const int DefaultMaxHammingDistance = 10;

    public string Name => "Deduplicate";

    public async Task ExecuteAsync(PipelineContext context, CancellationToken ct)
    {
        var repo = context.Services.GetRequiredService<IPhotoRepository>();
        var photos = await repo.GetByStatusAsync(PhotoStatus.Organized, ct);

        if (photos.Count == 0) return;

        // Compute perceptual hashes for photos that have files on disk
        foreach (var photo in photos)
        {
            ct.ThrowIfCancellationRequested();

            if (photo.PerceptualHash is not null) continue;

            try
            {
                if (File.Exists(photo.OriginalPath))
                    photo.PerceptualHash = await PerceptualHasher.ComputeHashAsync(photo.OriginalPath, ct);
            }
            catch (Exception)
            {
                // Skip photos that can't be hashed (corrupt files, etc.)
            }
        }

        // Pass 1: exact duplicates
        var exactGroups = DuplicateDetector.FindExactDuplicates(photos);
        var processedIds = new HashSet<Guid>();

        foreach (var group in exactGroups)
        {
            DuplicateResolver.Resolve(group);
            foreach (var p in group)
                processedIds.Add(p.Id);
        }

        // Pass 2: near-duplicates (only unprocessed photos)
        var remaining = photos.Where(p => !processedIds.Contains(p.Id)).ToList();
        var nearGroups = DuplicateDetector.FindNearDuplicates(remaining, DefaultMaxHammingDistance);

        foreach (var group in nearGroups)
        {
            DuplicateResolver.Resolve(group);
            foreach (var p in group)
                processedIds.Add(p.Id);
        }

        // Update status for all photos
        foreach (var photo in photos)
            photo.Status = PhotoStatus.Deduplicated;

        await repo.UpdateRangeAsync(photos, ct);
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests/SnapStack.Deduplicate.Tests --filter DeduplicateStepTests -v n`
Expected: 3 tests pass

- [ ] **Step 5: Run all tests**

Run: `dotnet test -v n`
Expected: All tests pass

- [ ] **Step 6: Commit**

```bash
git add src/SnapStack.Deduplicate/DeduplicateStep.cs tests/SnapStack.Deduplicate.Tests/DeduplicateStepTests.cs
git commit -m "feat: implement DeduplicateStep with exact and perceptual duplicate detection"
```

---

## Task 10: DeduplicateCommand (CLI)

**Files:**
- Create: `src/SnapStack.CLI/Commands/DeduplicateCommand.cs`
- Modify: `src/SnapStack.CLI/SnapStack.CLI.csproj`
- Modify: `src/SnapStack.CLI/Program.cs`

Wire up the `snap-stack deduplicate` CLI command.

- [ ] **Step 1: Add Deduplicate project reference to CLI .csproj**

Add to the `<ItemGroup>` with ProjectReferences in `src/SnapStack.CLI/SnapStack.CLI.csproj`:

```xml
<ProjectReference Include="..\SnapStack.Deduplicate\SnapStack.Deduplicate.csproj" />
```

- [ ] **Step 2: Create DeduplicateCommand**

Create `src/SnapStack.CLI/Commands/DeduplicateCommand.cs`:

```csharp
using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.Core.Configuration;
using SnapStack.Core.Pipeline;
using SnapStack.Data;
using SnapStack.Data.Repositories;
using SnapStack.Deduplicate;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class DeduplicateCommand : AsyncCommand<DeduplicateCommand.Settings>
{
    public class Settings : CommandSettings
    {
        [CommandOption("--db <PATH>")]
        [Description("Path to SQLite database file")]
        [DefaultValue("snapstack.db")]
        public string DatabasePath { get; set; } = "snapstack.db";

        [CommandOption("--threshold <VALUE>")]
        [Description("Max Hamming distance for perceptual similarity (0-64, default 10)")]
        [DefaultValue(10)]
        public int Threshold { get; set; } = 10;

        [CommandOption("--verbose")]
        [Description("Enable verbose logging")]
        [DefaultValue(false)]
        public bool Verbose { get; set; }
    }

    protected override async Task<int> ExecuteAsync(CommandContext commandContext, Settings settings, CancellationToken cancellationToken)
    {
        await using var services = BuildServices(settings);

        using (var scope = services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SnapStackDbContext>();
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        var options = new SnapStackOptions
        {
            DatabasePath = settings.DatabasePath,
            Verbose = settings.Verbose
        };

        var context = new PipelineContext
        {
            Options = options,
            Services = services
        };

        var step = new DeduplicateStep();

        await AnsiConsole.Status()
            .StartAsync("Detecting duplicates...", async ctx =>
            {
                await step.ExecuteAsync(context, cancellationToken);
            });

        using var scope2 = services.CreateScope();
        var repo = scope2.ServiceProvider.GetRequiredService<IPhotoRepository>();
        var counts = await repo.GetCountByStatusAsync(cancellationToken);
        counts.TryGetValue(Core.Models.PhotoStatus.Deduplicated, out var deduplicated);

        AnsiConsole.MarkupLine($"[green]Deduplication complete.[/] {deduplicated} photos processed.");
        return 0;
    }

    private static ServiceProvider BuildServices(Settings settings)
    {
        var services = new ServiceCollection();

        services.AddDbContext<SnapStackDbContext>(opts =>
            opts.UseSqlite($"Data Source={settings.DatabasePath}"));

        services.AddScoped<IPhotoRepository, PhotoRepository>();

        return services.BuildServiceProvider();
    }
}
```

- [ ] **Step 3: Register command in Program.cs**

Add to the `config` block in `src/SnapStack.CLI/Program.cs`, after the organize command:

```csharp
config.AddCommand<DeduplicateCommand>("deduplicate")
    .WithDescription("Detect and group duplicate photos");
```

- [ ] **Step 4: Build to verify**

Run: `dotnet build src/SnapStack.CLI -v q`
Expected: Build succeeds

- [ ] **Step 5: Run all tests**

Run: `dotnet test -v n`
Expected: All tests pass

- [ ] **Step 6: Commit**

```bash
git add src/SnapStack.CLI/Commands/DeduplicateCommand.cs src/SnapStack.CLI/SnapStack.CLI.csproj src/SnapStack.CLI/Program.cs
git commit -m "feat: add deduplicate CLI command"
```

---

## Task 11: Final Integration Verification

- [ ] **Step 1: Run full test suite**

Run: `dotnet test -v n`
Expected: All tests pass. Expected approximate count: ~47 tests (28 Phase 1 + 3 geocoder + 5 grouping + 4 organize step + 6 hasher + 9 detector/resolver + 3 dedup step = ~58, but some counts may vary based on exact test additions)

- [ ] **Step 2: Build release**

Run: `dotnet build -c Release -v q`
Expected: Clean build with no warnings

- [ ] **Step 3: Verify CLI commands are registered**

Run: `dotnet run --project src/SnapStack.CLI -- --help`
Expected: Shows `import`, `organize`, `deduplicate`, and `status` commands

- [ ] **Step 4: Commit any remaining changes**

If any cleanup was needed, commit it.

---

## Notes for Implementation

1. **GeoNames data file:** The `data/geonames/cities15000.txt` file must be downloaded manually from [GeoNames](http://download.geonames.org/export/dump/cities15000.zip) before the organize command can geocode. The `--geonames` flag is optional — if not provided, photos keep whatever Country/City was already set (or stay null).

2. **FileSize on PhotoRecord:** Task 8 adds `FileSize` to `PhotoRecord`. This means `ImportStep` should also be updated to populate it. If existing tests create PhotoRecords without FileSize, they'll default to 0 which is fine for non-dedup tests.

3. **EF Core migration:** Since we're adding `FileSize` to PhotoRecord and using `EnsureCreated()` (not migrations), the database schema auto-updates on fresh databases. For existing databases, you may need to delete and reimport. This is acceptable during development.

4. **Threshold CLI option:** The `--threshold` flag is accepted by DeduplicateCommand but not yet passed through to DeduplicateStep. This is wired up via SnapStackOptions if needed later — for now the default of 10 is hardcoded in the step. This is noted as a known simplification.
