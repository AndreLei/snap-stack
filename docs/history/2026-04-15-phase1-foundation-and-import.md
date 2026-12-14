# Phase 1: Foundation & Import — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Scaffold the SnapStack solution, build the core models/pipeline engine, data layer, and a fully working Import pipeline that reads Google Takeout exports into a SQLite database with reverse-geocoded locations.

**Architecture:** Layered .NET 10 solution with each pipeline step as a separate class library behind `IPipelineStep`. SQLite via EF Core for metadata. Spectre.Console for CLI. Offline reverse geocoding via GeoNames dataset.

**Tech Stack:** .NET 10, EF Core 10, Spectre.Console 0.55, MetadataExtractor 2.9, SixLabors.ImageSharp 3.1, Microsoft.Data.Sqlite 10.0

---

## File Structure

```
snap-stack/
├── SnapStack.sln
├── src/
│   ├── SnapStack.CLI/
│   │   ├── SnapStack.CLI.csproj
│   │   ├── Program.cs
│   │   └── Commands/
│   │       ├── ImportCommand.cs
│   │       ├── StatusCommand.cs
│   │       └── RunCommand.cs
│   ├── SnapStack.Core/
│   │   ├── SnapStack.Core.csproj
│   │   ├── Models/
│   │   │   ├── PhotoRecord.cs
│   │   │   ├── PhotoStatus.cs
│   │   │   └── EnhancementStatus.cs
│   │   ├── Pipeline/
│   │   │   ├── IPipelineStep.cs
│   │   │   ├── PipelineContext.cs
│   │   │   └── PipelineEngine.cs
│   │   └── Configuration/
│   │       └── SnapStackOptions.cs
│   ├── SnapStack.Data/
│   │   ├── SnapStack.Data.csproj
│   │   ├── SnapStackDbContext.cs
│   │   └── Repositories/
│   │       ├── IPhotoRepository.cs
│   │       └── PhotoRepository.cs
│   └── SnapStack.Import/
│       ├── SnapStack.Import.csproj
│       ├── ImportStep.cs
│       ├── Metadata/
│       │   ├── IMetadataReader.cs
│       │   ├── TakeoutJsonReader.cs
│       │   ├── ExifMetadataReader.cs
│       │   └── PhotoMetadata.cs
│       ├── Geocoding/
│       │   ├── IReverseGeocoder.cs
│       │   ├── GeoNamesGeocoder.cs
│       │   └── GeoNameEntry.cs
│       └── Hashing/
│           └── FileHasher.cs
├── tests/
│   ├── SnapStack.Core.Tests/
│   │   ├── SnapStack.Core.Tests.csproj
│   │   └── Pipeline/
│   │       └── PipelineEngineTests.cs
│   ├── SnapStack.Data.Tests/
│   │   ├── SnapStack.Data.Tests.csproj
│   │   └── PhotoRepositoryTests.cs
│   └── SnapStack.Import.Tests/
│       ├── SnapStack.Import.Tests.csproj
│       ├── TakeoutJsonReaderTests.cs
│       ├── ExifMetadataReaderTests.cs
│       ├── GeoNamesGeocoderTests.cs
│       ├── FileHasherTests.cs
│       ├── ImportStepTests.cs
│       └── TestData/
│           ├── sample.jpg
│           ├── sample.jpg.json
│           └── no_metadata.jpg
└── data/
    └── geonames/
        └── .gitkeep
```

---

## Task 1: Solution Scaffolding

**Files:**
- Create: `SnapStack.sln`
- Create: `src/SnapStack.CLI/SnapStack.CLI.csproj`
- Create: `src/SnapStack.Core/SnapStack.Core.csproj`
- Create: `src/SnapStack.Data/SnapStack.Data.csproj`
- Create: `src/SnapStack.Import/SnapStack.Import.csproj`
- Create: `tests/SnapStack.Core.Tests/SnapStack.Core.Tests.csproj`
- Create: `tests/SnapStack.Data.Tests/SnapStack.Data.Tests.csproj`
- Create: `tests/SnapStack.Import.Tests/SnapStack.Import.Tests.csproj`

- [ ] **Step 1: Create solution and source projects**

```bash
cd C:/Personal/Projects/snap-stack

dotnet new sln -n SnapStack

# Source projects
dotnet new console -n SnapStack.CLI -o src/SnapStack.CLI --framework net10.0
dotnet new classlib -n SnapStack.Core -o src/SnapStack.Core --framework net10.0
dotnet new classlib -n SnapStack.Data -o src/SnapStack.Data --framework net10.0
dotnet new classlib -n SnapStack.Import -o src/SnapStack.Import --framework net10.0

# Future layer projects (empty for now, just scaffolded)
dotnet new classlib -n SnapStack.Organize -o src/SnapStack.Organize --framework net10.0
dotnet new classlib -n SnapStack.Deduplicate -o src/SnapStack.Deduplicate --framework net10.0
dotnet new classlib -n SnapStack.Enhance -o src/SnapStack.Enhance --framework net10.0
dotnet new classlib -n SnapStack.Export -o src/SnapStack.Export --framework net10.0

# Test projects
dotnet new xunit -n SnapStack.Core.Tests -o tests/SnapStack.Core.Tests --framework net10.0
dotnet new xunit -n SnapStack.Data.Tests -o tests/SnapStack.Data.Tests --framework net10.0
dotnet new xunit -n SnapStack.Import.Tests -o tests/SnapStack.Import.Tests --framework net10.0
```

- [ ] **Step 2: Add all projects to the solution**

```bash
dotnet sln add src/SnapStack.CLI/SnapStack.CLI.csproj
dotnet sln add src/SnapStack.Core/SnapStack.Core.csproj
dotnet sln add src/SnapStack.Data/SnapStack.Data.csproj
dotnet sln add src/SnapStack.Import/SnapStack.Import.csproj
dotnet sln add src/SnapStack.Organize/SnapStack.Organize.csproj
dotnet sln add src/SnapStack.Deduplicate/SnapStack.Deduplicate.csproj
dotnet sln add src/SnapStack.Enhance/SnapStack.Enhance.csproj
dotnet sln add src/SnapStack.Export/SnapStack.Export.csproj
dotnet sln add tests/SnapStack.Core.Tests/SnapStack.Core.Tests.csproj
dotnet sln add tests/SnapStack.Data.Tests/SnapStack.Data.Tests.csproj
dotnet sln add tests/SnapStack.Import.Tests/SnapStack.Import.Tests.csproj
```

- [ ] **Step 3: Add project references**

```bash
# Core has no dependencies on other projects

# Data depends on Core
dotnet add src/SnapStack.Data/SnapStack.Data.csproj reference src/SnapStack.Core/SnapStack.Core.csproj

# Import depends on Core and Data
dotnet add src/SnapStack.Import/SnapStack.Import.csproj reference src/SnapStack.Core/SnapStack.Core.csproj
dotnet add src/SnapStack.Import/SnapStack.Import.csproj reference src/SnapStack.Data/SnapStack.Data.csproj

# CLI depends on all
dotnet add src/SnapStack.CLI/SnapStack.CLI.csproj reference src/SnapStack.Core/SnapStack.Core.csproj
dotnet add src/SnapStack.CLI/SnapStack.CLI.csproj reference src/SnapStack.Data/SnapStack.Data.csproj
dotnet add src/SnapStack.CLI/SnapStack.CLI.csproj reference src/SnapStack.Import/SnapStack.Import.csproj

# Test project references
dotnet add tests/SnapStack.Core.Tests/SnapStack.Core.Tests.csproj reference src/SnapStack.Core/SnapStack.Core.csproj
dotnet add tests/SnapStack.Data.Tests/SnapStack.Data.Tests.csproj reference src/SnapStack.Data/SnapStack.Data.csproj
dotnet add tests/SnapStack.Data.Tests/SnapStack.Data.Tests.csproj reference src/SnapStack.Core/SnapStack.Core.csproj
dotnet add tests/SnapStack.Import.Tests/SnapStack.Import.Tests.csproj reference src/SnapStack.Import/SnapStack.Import.csproj
dotnet add tests/SnapStack.Import.Tests/SnapStack.Import.Tests.csproj reference src/SnapStack.Core/SnapStack.Core.csproj
dotnet add tests/SnapStack.Import.Tests/SnapStack.Import.Tests.csproj reference src/SnapStack.Data/SnapStack.Data.csproj
```

- [ ] **Step 4: Add NuGet packages**

```bash
# Core - no external packages needed

# Data
dotnet add src/SnapStack.Data/SnapStack.Data.csproj package Microsoft.EntityFrameworkCore.Sqlite --version 10.0.6

# Import
dotnet add src/SnapStack.Import/SnapStack.Import.csproj package MetadataExtractor --version 2.9.3
dotnet add src/SnapStack.Import/SnapStack.Import.csproj package SixLabors.ImageSharp --version 3.1.12

# CLI
dotnet add src/SnapStack.CLI/SnapStack.CLI.csproj package Spectre.Console --version 0.55.0
dotnet add src/SnapStack.CLI/SnapStack.CLI.csproj package Spectre.Console.Cli --version 0.55.0
dotnet add src/SnapStack.CLI/SnapStack.CLI.csproj package Microsoft.Extensions.DependencyInjection --version 10.0.0

# Test projects
dotnet add tests/SnapStack.Data.Tests/SnapStack.Data.Tests.csproj package Microsoft.EntityFrameworkCore.InMemory --version 10.0.6
```

- [ ] **Step 5: Enable nullable reference types and create .gitignore**

Add `<Nullable>enable</Nullable>` to all `.csproj` files (should be default in .NET 10 templates). Create a `.gitignore`:

```gitignore
## .NET
bin/
obj/
*.user
*.suo
*.cache
*.vs/
.idea/

## SQLite
*.db
*.db-shm
*.db-wal

## GeoNames data (downloaded at runtime)
data/geonames/*.txt
data/geonames/*.zip

## OS
Thumbs.db
.DS_Store
```

- [ ] **Step 6: Verify solution builds**

```bash
dotnet build SnapStack.sln
```

Expected: Build succeeded with 0 errors.

- [ ] **Step 7: Commit**

```bash
git init
git add -A
git commit -m "chore: scaffold SnapStack solution with all projects and dependencies"
```

---

## Task 2: Core Models and Interfaces

**Files:**
- Create: `src/SnapStack.Core/Models/PhotoStatus.cs`
- Create: `src/SnapStack.Core/Models/EnhancementStatus.cs`
- Create: `src/SnapStack.Core/Models/PhotoRecord.cs`
- Create: `src/SnapStack.Core/Pipeline/IPipelineStep.cs`
- Create: `src/SnapStack.Core/Pipeline/PipelineContext.cs`
- Create: `src/SnapStack.Core/Configuration/SnapStackOptions.cs`

- [ ] **Step 1: Create enums**

`src/SnapStack.Core/Models/PhotoStatus.cs`:
```csharp
namespace SnapStack.Core.Models;

public enum PhotoStatus
{
    Imported,
    Organized,
    Deduplicated,
    Enhanced,
    Exported
}
```

`src/SnapStack.Core/Models/EnhancementStatus.cs`:
```csharp
namespace SnapStack.Core.Models;

public enum EnhancementStatus
{
    None,
    Pending,
    Completed,
    Failed
}
```

- [ ] **Step 2: Create PhotoRecord entity**

`src/SnapStack.Core/Models/PhotoRecord.cs`:
```csharp
namespace SnapStack.Core.Models;

public class PhotoRecord
{
    public Guid Id { get; set; }
    public required string OriginalPath { get; set; }
    public required string FileName { get; set; }
    public DateTime? DateTaken { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? Country { get; set; }
    public string? City { get; set; }
    public required string FileHash { get; set; }
    public string? PerceptualHash { get; set; }
    public Guid? DuplicateGroupId { get; set; }
    public bool IsPreferred { get; set; } = true;
    public EnhancementStatus EnhancementStatus { get; set; } = EnhancementStatus.None;
    public string? OutputPath { get; set; }
    public PhotoStatus Status { get; set; } = PhotoStatus.Imported;
    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
}
```

- [ ] **Step 3: Create pipeline interfaces and context**

`src/SnapStack.Core/Pipeline/IPipelineStep.cs`:
```csharp
namespace SnapStack.Core.Pipeline;

public interface IPipelineStep
{
    string Name { get; }
    Task ExecuteAsync(PipelineContext context, CancellationToken ct = default);
}
```

`src/SnapStack.Core/Configuration/SnapStackOptions.cs`:
```csharp
namespace SnapStack.Core.Configuration;

public class SnapStackOptions
{
    public required string DatabasePath { get; set; }
    public string? InputPath { get; set; }
    public string? OutputPath { get; set; }
    public int MaxParallelism { get; set; } = Environment.ProcessorCount;
    public bool Verbose { get; set; }
}
```

`src/SnapStack.Core/Pipeline/PipelineContext.cs`:
```csharp
using SnapStack.Core.Configuration;

namespace SnapStack.Core.Pipeline;

public class PipelineContext
{
    public required SnapStackOptions Options { get; init; }
    public IServiceProvider Services { get; init; } = null!;
}
```

- [ ] **Step 4: Verify build**

```bash
dotnet build src/SnapStack.Core/SnapStack.Core.csproj
```

Expected: Build succeeded.

- [ ] **Step 5: Commit**

```bash
git add src/SnapStack.Core/
git commit -m "feat: add core models, enums, and pipeline interfaces"
```

---

## Task 3: Data Layer (EF Core + SQLite)

**Files:**
- Create: `src/SnapStack.Data/SnapStackDbContext.cs`
- Create: `src/SnapStack.Data/Repositories/IPhotoRepository.cs`
- Create: `src/SnapStack.Data/Repositories/PhotoRepository.cs`
- Test: `tests/SnapStack.Data.Tests/PhotoRepositoryTests.cs`

- [ ] **Step 1: Write failing tests for PhotoRepository**

`tests/SnapStack.Data.Tests/PhotoRepositoryTests.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using SnapStack.Core.Models;
using SnapStack.Data;
using SnapStack.Data.Repositories;

namespace SnapStack.Data.Tests;

public class PhotoRepositoryTests : IDisposable
{
    private readonly SnapStackDbContext _db;
    private readonly PhotoRepository _repo;

    public PhotoRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<SnapStackDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        _db = new SnapStackDbContext(options);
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

    private static PhotoRecord CreatePhoto(string fileName, string hash) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = $"/photos/{fileName}",
        FileName = fileName,
        FileHash = hash
    };

    public void Dispose() => _db.Dispose();
}
```

- [ ] **Step 2: Run tests to verify they fail**

```bash
dotnet test tests/SnapStack.Data.Tests/ --verbosity quiet
```

Expected: Build errors — `SnapStackDbContext`, `PhotoRepository`, `IPhotoRepository` don't exist yet.

- [ ] **Step 3: Implement DbContext**

`src/SnapStack.Data/SnapStackDbContext.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using SnapStack.Core.Models;

namespace SnapStack.Data;

public class SnapStackDbContext : DbContext
{
    public DbSet<PhotoRecord> Photos => Set<PhotoRecord>();

    public SnapStackDbContext(DbContextOptions<SnapStackDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PhotoRecord>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.HasIndex(p => p.FileHash);
            entity.HasIndex(p => p.OriginalPath);
            entity.HasIndex(p => p.Status);
            entity.HasIndex(p => p.DuplicateGroupId);
            entity.Property(p => p.Status).HasConversion<string>();
            entity.Property(p => p.EnhancementStatus).HasConversion<string>();
        });
    }
}
```

- [ ] **Step 4: Implement IPhotoRepository and PhotoRepository**

`src/SnapStack.Data/Repositories/IPhotoRepository.cs`:
```csharp
using SnapStack.Core.Models;

namespace SnapStack.Data.Repositories;

public interface IPhotoRepository
{
    Task AddAsync(PhotoRecord photo, CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<PhotoRecord> photos, CancellationToken ct = default);
    Task<PhotoRecord?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<bool> ExistsByHashAsync(string fileHash, CancellationToken ct = default);
    Task<List<PhotoRecord>> GetByStatusAsync(PhotoStatus status, CancellationToken ct = default);
    Task UpdateAsync(PhotoRecord photo, CancellationToken ct = default);
    Task<Dictionary<PhotoStatus, int>> GetCountByStatusAsync(CancellationToken ct = default);
}
```

`src/SnapStack.Data/Repositories/PhotoRepository.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using SnapStack.Core.Models;

namespace SnapStack.Data.Repositories;

public class PhotoRepository : IPhotoRepository
{
    private readonly SnapStackDbContext _db;

    public PhotoRepository(SnapStackDbContext db) => _db = db;

    public async Task AddAsync(PhotoRecord photo, CancellationToken ct = default)
    {
        _db.Photos.Add(photo);
        await _db.SaveChangesAsync(ct);
    }

    public async Task AddRangeAsync(IEnumerable<PhotoRecord> photos, CancellationToken ct = default)
    {
        _db.Photos.AddRange(photos);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<PhotoRecord?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _db.Photos.FindAsync([id], ct);

    public async Task<bool> ExistsByHashAsync(string fileHash, CancellationToken ct = default)
        => await _db.Photos.AnyAsync(p => p.FileHash == fileHash, ct);

    public async Task<List<PhotoRecord>> GetByStatusAsync(PhotoStatus status, CancellationToken ct = default)
        => await _db.Photos.Where(p => p.Status == status).ToListAsync(ct);

    public async Task UpdateAsync(PhotoRecord photo, CancellationToken ct = default)
    {
        _db.Photos.Update(photo);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<Dictionary<PhotoStatus, int>> GetCountByStatusAsync(CancellationToken ct = default)
        => await _db.Photos
            .GroupBy(p => p.Status)
            .ToDictionaryAsync(g => g.Key, g => g.Count(), ct);
}
```

- [ ] **Step 5: Run tests to verify they pass**

```bash
dotnet test tests/SnapStack.Data.Tests/ --verbosity normal
```

Expected: All 6 tests pass.

- [ ] **Step 6: Commit**

```bash
git add src/SnapStack.Data/ tests/SnapStack.Data.Tests/
git commit -m "feat: add EF Core data layer with PhotoRepository and tests"
```

---

## Task 4: Pipeline Engine

**Files:**
- Create: `src/SnapStack.Core/Pipeline/PipelineEngine.cs`
- Test: `tests/SnapStack.Core.Tests/Pipeline/PipelineEngineTests.cs`

- [ ] **Step 1: Write failing tests for PipelineEngine**

`tests/SnapStack.Core.Tests/Pipeline/PipelineEngineTests.cs`:
```csharp
using SnapStack.Core.Configuration;
using SnapStack.Core.Pipeline;

namespace SnapStack.Core.Tests.Pipeline;

public class PipelineEngineTests
{
    [Fact]
    public async Task ExecuteAsync_RunsStepsInOrder()
    {
        var executionOrder = new List<string>();
        var steps = new IPipelineStep[]
        {
            new FakeStep("Step1", executionOrder),
            new FakeStep("Step2", executionOrder),
            new FakeStep("Step3", executionOrder)
        };
        var engine = new PipelineEngine(steps);
        var context = CreateContext();

        await engine.ExecuteAsync(context);

        Assert.Equal(["Step1", "Step2", "Step3"], executionOrder);
    }

    [Fact]
    public async Task ExecuteAsync_StopsOnCancellation()
    {
        var executionOrder = new List<string>();
        var cts = new CancellationTokenSource();
        var steps = new IPipelineStep[]
        {
            new FakeStep("Step1", executionOrder, onExecute: () => cts.Cancel()),
            new FakeStep("Step2", executionOrder)
        };
        var engine = new PipelineEngine(steps);
        var context = CreateContext();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => engine.ExecuteAsync(context, cts.Token));

        Assert.Equal(["Step1"], executionOrder);
    }

    [Fact]
    public async Task ExecuteAsync_PropagatesStepException()
    {
        var steps = new IPipelineStep[]
        {
            new FakeStep("Boom", [], onExecute: () => throw new InvalidOperationException("test error"))
        };
        var engine = new PipelineEngine(steps);
        var context = CreateContext();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => engine.ExecuteAsync(context));
        Assert.Equal("test error", ex.Message);
    }

    private static PipelineContext CreateContext() => new()
    {
        Options = new SnapStackOptions { DatabasePath = ":memory:" }
    };

    private class FakeStep(string name, List<string> log, Action? onExecute = null) : IPipelineStep
    {
        public string Name => name;

        public Task ExecuteAsync(PipelineContext context, CancellationToken ct = default)
        {
            onExecute?.Invoke();
            ct.ThrowIfCancellationRequested();
            log.Add(name);
            return Task.CompletedTask;
        }
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

```bash
dotnet test tests/SnapStack.Core.Tests/ --verbosity quiet
```

Expected: Build error — `PipelineEngine` doesn't exist.

- [ ] **Step 3: Implement PipelineEngine**

`src/SnapStack.Core/Pipeline/PipelineEngine.cs`:
```csharp
namespace SnapStack.Core.Pipeline;

public class PipelineEngine
{
    private readonly IReadOnlyList<IPipelineStep> _steps;

    public PipelineEngine(IEnumerable<IPipelineStep> steps)
        => _steps = steps.ToList();

    public async Task ExecuteAsync(PipelineContext context, CancellationToken ct = default)
    {
        foreach (var step in _steps)
        {
            ct.ThrowIfCancellationRequested();
            await step.ExecuteAsync(context, ct);
        }
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test tests/SnapStack.Core.Tests/ --verbosity normal
```

Expected: All 3 tests pass.

- [ ] **Step 5: Commit**

```bash
git add src/SnapStack.Core/Pipeline/PipelineEngine.cs tests/SnapStack.Core.Tests/
git commit -m "feat: add pipeline engine with ordered step execution"
```

---

## Task 5: Import — Takeout JSON Sidecar Reader

**Files:**
- Create: `src/SnapStack.Import/Metadata/PhotoMetadata.cs`
- Create: `src/SnapStack.Import/Metadata/IMetadataReader.cs`
- Create: `src/SnapStack.Import/Metadata/TakeoutJsonReader.cs`
- Test: `tests/SnapStack.Import.Tests/TakeoutJsonReaderTests.cs`

- [ ] **Step 1: Create PhotoMetadata DTO and IMetadataReader interface**

`src/SnapStack.Import/Metadata/PhotoMetadata.cs`:
```csharp
namespace SnapStack.Import.Metadata;

public record PhotoMetadata
{
    public DateTime? DateTaken { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public string? Description { get; init; }
}
```

`src/SnapStack.Import/Metadata/IMetadataReader.cs`:
```csharp
namespace SnapStack.Import.Metadata;

public interface IMetadataReader
{
    PhotoMetadata? Read(string imagePath);
}
```

- [ ] **Step 2: Write failing tests for TakeoutJsonReader**

`tests/SnapStack.Import.Tests/TakeoutJsonReaderTests.cs`:
```csharp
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
```

- [ ] **Step 3: Run tests to verify they fail**

```bash
dotnet test tests/SnapStack.Import.Tests/ --verbosity quiet
```

Expected: Build error — `TakeoutJsonReader` doesn't exist.

- [ ] **Step 4: Implement TakeoutJsonReader**

`src/SnapStack.Import/Metadata/TakeoutJsonReader.cs`:
```csharp
using System.Text.Json;

namespace SnapStack.Import.Metadata;

public class TakeoutJsonReader : IMetadataReader
{
    private static readonly DateTime Epoch = new(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public PhotoMetadata? Read(string imagePath)
    {
        var jsonPath = FindSidecarPath(imagePath);
        if (jsonPath is null) return null;

        var json = File.ReadAllText(jsonPath);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        return new PhotoMetadata
        {
            DateTaken = ParseTimestamp(root),
            Latitude = ParseCoordinate(root, "geoData", "latitude"),
            Longitude = ParseCoordinate(root, "geoData", "longitude"),
            Description = root.TryGetProperty("description", out var desc) ? desc.GetString() : null
        };
    }

    private static string? FindSidecarPath(string imagePath)
    {
        // Try "photo.jpg.json" first, then "photo.json"
        var withExt = imagePath + ".json";
        if (File.Exists(withExt)) return withExt;

        var withoutExt = Path.ChangeExtension(imagePath, ".json");
        if (File.Exists(withoutExt)) return withoutExt;

        return null;
    }

    private static DateTime? ParseTimestamp(JsonElement root)
    {
        if (!root.TryGetProperty("photoTakenTime", out var timeObj)) return null;
        if (!timeObj.TryGetProperty("timestamp", out var ts)) return null;

        if (long.TryParse(ts.GetString(), out var seconds))
            return Epoch.AddSeconds(seconds);

        return null;
    }

    private static double? ParseCoordinate(JsonElement root, string section, string field)
    {
        if (!root.TryGetProperty(section, out var geo)) return null;
        if (!geo.TryGetProperty(field, out var val)) return null;

        var coord = val.GetDouble();
        // Google uses 0,0 to mean "no data"
        return coord is 0.0 ? null : coord;
    }
}
```

- [ ] **Step 5: Run tests to verify they pass**

```bash
dotnet test tests/SnapStack.Import.Tests/ --verbosity normal
```

Expected: All 4 tests pass.

- [ ] **Step 6: Commit**

```bash
git add src/SnapStack.Import/Metadata/ tests/SnapStack.Import.Tests/TakeoutJsonReaderTests.cs
git commit -m "feat: add Takeout JSON sidecar metadata reader"
```

---

## Task 6: Import — EXIF Metadata Reader

**Files:**
- Create: `src/SnapStack.Import/Metadata/ExifMetadataReader.cs`
- Test: `tests/SnapStack.Import.Tests/ExifMetadataReaderTests.cs`
- Test data: `tests/SnapStack.Import.Tests/TestData/` (sample images)

- [ ] **Step 1: Create a test image with EXIF data**

We need a real JPEG with EXIF for testing. Use ImageSharp to generate one programmatically in the test:

`tests/SnapStack.Import.Tests/ExifMetadataReaderTests.cs`:
```csharp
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

    private string CreateTestImageWithExif(string dateTime, double latitude, double longitude)
    {
        var imagePath = Path.Combine(_tempDir, $"exif_{Guid.NewGuid()}.jpg");
        using var image = new Image<Rgba32>(100, 100);

        var exif = image.Metadata.ExifProfile ?? new ExifProfile();
        exif.SetValue(ExifTag.DateTimeOriginal, dateTime);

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
```

- [ ] **Step 2: Run tests to verify they fail**

```bash
dotnet test tests/SnapStack.Import.Tests/ --filter "ExifMetadata" --verbosity quiet
```

Expected: Build error — `ExifMetadataReader` doesn't exist.

- [ ] **Step 3: Implement ExifMetadataReader**

`src/SnapStack.Import/Metadata/ExifMetadataReader.cs`:
```csharp
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;

namespace SnapStack.Import.Metadata;

public class ExifMetadataReader : IMetadataReader
{
    public PhotoMetadata? Read(string imagePath)
    {
        try
        {
            var directories = ImageMetadataReader.ReadMetadata(imagePath);
            var date = ReadDate(directories);
            var (lat, lon) = ReadGps(directories);

            if (date is null && lat is null)
                return null;

            return new PhotoMetadata
            {
                DateTaken = date,
                Latitude = lat,
                Longitude = lon
            };
        }
        catch (ImageProcessingException)
        {
            return null;
        }
    }

    private static DateTime? ReadDate(IReadOnlyList<MetadataExtractor.Directory> directories)
    {
        var subIfd = directories.OfType<ExifSubIfdDirectory>().FirstOrDefault();
        if (subIfd is null) return null;

        if (subIfd.TryGetDateTime(ExifDirectoryBase.TagDateTimeOriginal, out var date))
            return date;

        return null;
    }

    private static (double? lat, double? lon) ReadGps(IReadOnlyList<MetadataExtractor.Directory> directories)
    {
        var gps = directories.OfType<GpsDirectory>().FirstOrDefault();
        if (gps is null) return (null, null);

        var location = gps.GetGeoLocation();
        if (location is null) return (null, null);

        return (location.Latitude, location.Longitude);
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test tests/SnapStack.Import.Tests/ --filter "ExifMetadata" --verbosity normal
```

Expected: All 2 tests pass.

- [ ] **Step 5: Commit**

```bash
git add src/SnapStack.Import/Metadata/ExifMetadataReader.cs tests/SnapStack.Import.Tests/ExifMetadataReaderTests.cs
git commit -m "feat: add EXIF metadata reader using MetadataExtractor"
```

---

## Task 7: Import — File Hasher

**Files:**
- Create: `src/SnapStack.Import/Hashing/FileHasher.cs`
- Test: `tests/SnapStack.Import.Tests/FileHasherTests.cs`

- [ ] **Step 1: Write failing tests**

`tests/SnapStack.Import.Tests/FileHasherTests.cs`:
```csharp
using SnapStack.Import.Hashing;

namespace SnapStack.Import.Tests;

public class FileHasherTests : IDisposable
{
    private readonly string _tempDir;

    public FileHasherTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"snapstack_test_{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task ComputeHashAsync_ReturnsDeterministicHash()
    {
        var path = Path.Combine(_tempDir, "test.bin");
        await File.WriteAllBytesAsync(path, [1, 2, 3, 4, 5]);

        var hash1 = await FileHasher.ComputeHashAsync(path);
        var hash2 = await FileHasher.ComputeHashAsync(path);

        Assert.Equal(hash1, hash2);
        Assert.NotEmpty(hash1);
    }

    [Fact]
    public async Task ComputeHashAsync_DifferentContentProducesDifferentHash()
    {
        var path1 = Path.Combine(_tempDir, "a.bin");
        var path2 = Path.Combine(_tempDir, "b.bin");
        await File.WriteAllBytesAsync(path1, [1, 2, 3]);
        await File.WriteAllBytesAsync(path2, [4, 5, 6]);

        var hash1 = await FileHasher.ComputeHashAsync(path1);
        var hash2 = await FileHasher.ComputeHashAsync(path2);

        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public async Task ComputeHashAsync_SameContentDifferentFileName_ProducesSameHash()
    {
        var path1 = Path.Combine(_tempDir, "copy1.bin");
        var path2 = Path.Combine(_tempDir, "copy2.bin");
        var content = new byte[] { 10, 20, 30, 40 };
        await File.WriteAllBytesAsync(path1, content);
        await File.WriteAllBytesAsync(path2, content);

        var hash1 = await FileHasher.ComputeHashAsync(path1);
        var hash2 = await FileHasher.ComputeHashAsync(path2);

        Assert.Equal(hash1, hash2);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

```bash
dotnet test tests/SnapStack.Import.Tests/ --filter "FileHasher" --verbosity quiet
```

Expected: Build error — `FileHasher` doesn't exist.

- [ ] **Step 3: Implement FileHasher**

`src/SnapStack.Import/Hashing/FileHasher.cs`:
```csharp
using System.Security.Cryptography;

namespace SnapStack.Import.Hashing;

public static class FileHasher
{
    public static async Task<string> ComputeHashAsync(string filePath, CancellationToken ct = default)
    {
        await using var stream = File.OpenRead(filePath);
        var hashBytes = await SHA256.HashDataAsync(stream, ct);
        return Convert.ToHexStringLower(hashBytes);
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test tests/SnapStack.Import.Tests/ --filter "FileHasher" --verbosity normal
```

Expected: All 3 tests pass.

- [ ] **Step 5: Commit**

```bash
git add src/SnapStack.Import/Hashing/ tests/SnapStack.Import.Tests/FileHasherTests.cs
git commit -m "feat: add SHA256 file hasher for duplicate detection"
```

---

## Task 8: Import — Offline Reverse Geocoder (GeoNames)

**Files:**
- Create: `src/SnapStack.Import/Geocoding/GeoNameEntry.cs`
- Create: `src/SnapStack.Import/Geocoding/IReverseGeocoder.cs`
- Create: `src/SnapStack.Import/Geocoding/GeoNamesGeocoder.cs`
- Test: `tests/SnapStack.Import.Tests/GeoNamesGeocoderTests.cs`

- [ ] **Step 1: Write failing tests**

`tests/SnapStack.Import.Tests/GeoNamesGeocoderTests.cs`:
```csharp
using SnapStack.Import.Geocoding;

namespace SnapStack.Import.Tests;

public class GeoNamesGeocoderTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dataFile;

    public GeoNamesGeocoderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"snapstack_test_{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);

        // GeoNames cities15000.txt format: tab-separated
        // Fields: geonameid, name, asciiname, alternatenames, latitude, longitude,
        //         feature_class, feature_code, country_code, cc2, admin1, admin2,
        //         admin3, admin4, population, elevation, dem, timezone, modification_date
        _dataFile = Path.Combine(_tempDir, "cities15000.txt");
        File.WriteAllText(_dataFile, string.Join("\n",
        [
            "3128760\tBarcelona\tBarcelona\t\t41.38879\t2.15899\tP\tPPLA\tES\t\t56\t08\t08019\t\t1620343\t\t47\tEurope/Madrid\t2024-01-01",
            "2950159\tBerlin\tBerlin\t\t52.52437\t13.41053\tP\tPPLA\tDE\t\t16\t00\t\t\t3748148\t\t34\tEurope/Berlin\t2024-01-01",
            "5128581\tNew York City\tNew York City\t\t40.71427\t-74.00597\tP\tPPLA\tUS\t\t36\t061\t\t\t8175133\t\t10\tAmerica/New_York\t2024-01-01"
        ]));
    }

    [Fact]
    public async Task Lookup_NearBarcelona_ReturnsBarcelonaSpain()
    {
        var geocoder = await GeoNamesGeocoder.LoadAsync(_dataFile);

        var result = geocoder.Lookup(41.39, 2.16);

        Assert.NotNull(result);
        Assert.Equal("Barcelona", result.Value.City);
        Assert.Equal("ES", result.Value.CountryCode);
    }

    [Fact]
    public async Task Lookup_NearBerlin_ReturnsBerlinGermany()
    {
        var geocoder = await GeoNamesGeocoder.LoadAsync(_dataFile);

        var result = geocoder.Lookup(52.52, 13.41);

        Assert.NotNull(result);
        Assert.Equal("Berlin", result.Value.City);
        Assert.Equal("DE", result.Value.CountryCode);
    }

    [Fact]
    public async Task Lookup_MiddleOfOcean_ReturnsNearestCity()
    {
        var geocoder = await GeoNamesGeocoder.LoadAsync(_dataFile);

        // Middle of the Atlantic — should still return the nearest city
        var result = geocoder.Lookup(40.0, -30.0);

        Assert.NotNull(result);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

```bash
dotnet test tests/SnapStack.Import.Tests/ --filter "GeoNames" --verbosity quiet
```

Expected: Build error — `GeoNamesGeocoder` doesn't exist.

- [ ] **Step 3: Implement GeoNameEntry and IReverseGeocoder**

`src/SnapStack.Import/Geocoding/GeoNameEntry.cs`:
```csharp
namespace SnapStack.Import.Geocoding;

public readonly record struct GeoNameEntry(
    string City,
    string CountryCode,
    double Latitude,
    double Longitude);
```

`src/SnapStack.Import/Geocoding/IReverseGeocoder.cs`:
```csharp
namespace SnapStack.Import.Geocoding;

public interface IReverseGeocoder
{
    (string City, string CountryCode)? Lookup(double latitude, double longitude);
}
```

- [ ] **Step 4: Implement GeoNamesGeocoder**

Uses a simple nearest-neighbor search with Haversine distance. With ~25K cities, a linear scan completes in under 1ms — no need for a KD-tree at this scale.

`src/SnapStack.Import/Geocoding/GeoNamesGeocoder.cs`:
```csharp
namespace SnapStack.Import.Geocoding;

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
        const double r = 6371.0; // Earth radius in km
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

- [ ] **Step 5: Run tests to verify they pass**

```bash
dotnet test tests/SnapStack.Import.Tests/ --filter "GeoNames" --verbosity normal
```

Expected: All 3 tests pass.

- [ ] **Step 6: Commit**

```bash
git add src/SnapStack.Import/Geocoding/ tests/SnapStack.Import.Tests/GeoNamesGeocoderTests.cs
git commit -m "feat: add offline reverse geocoder using GeoNames dataset"
```

---

## Task 9: Import — ImportStep Orchestrator

**Files:**
- Create: `src/SnapStack.Import/ImportStep.cs`
- Test: `tests/SnapStack.Import.Tests/ImportStepTests.cs`

- [ ] **Step 1: Write failing tests for ImportStep**

`tests/SnapStack.Import.Tests/ImportStepTests.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using SnapStack.Core.Configuration;
using SnapStack.Core.Models;
using SnapStack.Core.Pipeline;
using SnapStack.Data;
using SnapStack.Data.Repositories;
using SnapStack.Import.Geocoding;
using SnapStack.Import.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace SnapStack.Import.Tests;

public class ImportStepTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _inputDir;
    private readonly SnapStackDbContext _db;
    private readonly ServiceProvider _serviceProvider;

    public ImportStepTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"snapstack_test_{Guid.NewGuid()}");
        _inputDir = Path.Combine(_tempDir, "input");
        Directory.CreateDirectory(_inputDir);

        var dbOptions = new DbContextOptionsBuilder<SnapStackDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new SnapStackDbContext(dbOptions);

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

        await step.ExecuteAsync(context);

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

        await step.ExecuteAsync(context);
        var countAfterFirst = await _db.Photos.CountAsync();

        await step.ExecuteAsync(context);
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

        await step.ExecuteAsync(context);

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

        await step.ExecuteAsync(context);

        var count = await _db.Photos.CountAsync();
        Assert.Equal(1, count);
    }

    private void CreateTestPhoto(string fileName, string? jsonSidecar)
    {
        var imagePath = Path.Combine(_inputDir, fileName);
        // Create a minimal valid file
        File.WriteAllBytes(imagePath, [0xFF, 0xD8, 0xFF, 0xE0]);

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
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

```bash
dotnet test tests/SnapStack.Import.Tests/ --filter "ImportStep" --verbosity quiet
```

Expected: Build error — `ImportStep` doesn't exist.

- [ ] **Step 3: Implement ImportStep**

`src/SnapStack.Import/ImportStep.cs`:
```csharp
using Microsoft.Extensions.DependencyInjection;
using SnapStack.Core.Models;
using SnapStack.Core.Pipeline;
using SnapStack.Data.Repositories;
using SnapStack.Import.Hashing;
using SnapStack.Import.Metadata;

namespace SnapStack.Import;

public class ImportStep : IPipelineStep
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".heic", ".heif", ".webp", ".bmp", ".tiff", ".tif", ".gif"
    };

    public string Name => "Import";

    public async Task ExecuteAsync(PipelineContext context, CancellationToken ct = default)
    {
        var inputPath = context.Options.InputPath
            ?? throw new InvalidOperationException("InputPath is required for import.");

        var repo = context.Services.GetRequiredService<IPhotoRepository>();
        var metadataReaders = context.Services.GetServices<IMetadataReader>().ToList();

        var imageFiles = Directory.EnumerateFiles(inputPath, "*.*", SearchOption.AllDirectories)
            .Where(f => SupportedExtensions.Contains(Path.GetExtension(f)));

        foreach (var filePath in imageFiles)
        {
            ct.ThrowIfCancellationRequested();

            var fileHash = await FileHasher.ComputeHashAsync(filePath, ct);

            if (await repo.ExistsByHashAsync(fileHash, ct))
                continue;

            var metadata = ReadMetadata(filePath, metadataReaders);

            var photo = new PhotoRecord
            {
                Id = Guid.NewGuid(),
                OriginalPath = Path.GetFullPath(filePath),
                FileName = Path.GetFileName(filePath),
                FileHash = fileHash,
                DateTaken = metadata?.DateTaken,
                Latitude = metadata?.Latitude,
                Longitude = metadata?.Longitude,
                Status = PhotoStatus.Imported
            };

            await repo.AddAsync(photo, ct);
        }
    }

    private static PhotoMetadata? ReadMetadata(string imagePath, List<IMetadataReader> readers)
    {
        foreach (var reader in readers)
        {
            var metadata = reader.Read(imagePath);
            if (metadata is not null)
                return metadata;
        }
        return null;
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test tests/SnapStack.Import.Tests/ --filter "ImportStep" --verbosity normal
```

Expected: All 4 tests pass.

- [ ] **Step 5: Commit**

```bash
git add src/SnapStack.Import/ImportStep.cs tests/SnapStack.Import.Tests/ImportStepTests.cs
git commit -m "feat: add ImportStep orchestrator for Takeout photo ingestion"
```

---

## Task 10: CLI Commands and DI Wiring

**Files:**
- Create: `src/SnapStack.CLI/Commands/ImportCommand.cs`
- Create: `src/SnapStack.CLI/Commands/StatusCommand.cs`
- Modify: `src/SnapStack.CLI/Program.cs`

- [ ] **Step 1: Implement ImportCommand**

`src/SnapStack.CLI/Commands/ImportCommand.cs`:
```csharp
using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.Core.Configuration;
using SnapStack.Core.Pipeline;
using SnapStack.Data;
using SnapStack.Data.Repositories;
using SnapStack.Import;
using SnapStack.Import.Metadata;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class ImportCommand : AsyncCommand<ImportCommand.Settings>
{
    public class Settings : CommandSettings
    {
        [CommandOption("--input <PATH>")]
        [Description("Path to Google Takeout extracted folder")]
        public required string InputPath { get; set; }

        [CommandOption("--db <PATH>")]
        [Description("Path to SQLite database file")]
        [DefaultValue("snapstack.db")]
        public string DatabasePath { get; set; } = "snapstack.db";

        [CommandOption("--verbose")]
        [Description("Enable verbose logging")]
        [DefaultValue(false)]
        public bool Verbose { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext commandContext, Settings settings)
    {
        if (!Directory.Exists(settings.InputPath))
        {
            AnsiConsole.MarkupLine($"[red]Error:[/] Input directory not found: {settings.InputPath}");
            return 1;
        }

        var services = BuildServices(settings);
        var db = services.GetRequiredService<SnapStackDbContext>();
        await db.Database.EnsureCreatedAsync();

        var options = new SnapStackOptions
        {
            DatabasePath = settings.DatabasePath,
            InputPath = settings.InputPath,
            Verbose = settings.Verbose
        };

        var context = new PipelineContext
        {
            Options = options,
            Services = services
        };

        var step = new ImportStep();

        await AnsiConsole.Status()
            .StartAsync("Importing photos...", async ctx =>
            {
                await step.ExecuteAsync(context);
            });

        var repo = services.GetRequiredService<IPhotoRepository>();
        var counts = await repo.GetCountByStatusAsync();
        var total = counts.Values.Sum();

        AnsiConsole.MarkupLine($"[green]Import complete.[/] {total} photos in database.");
        return 0;
    }

    private static ServiceProvider BuildServices(Settings settings)
    {
        var services = new ServiceCollection();

        services.AddDbContext<SnapStackDbContext>(opts =>
            opts.UseSqlite($"Data Source={settings.DatabasePath}"));

        services.AddScoped<IPhotoRepository, PhotoRepository>();
        services.AddSingleton<IMetadataReader, TakeoutJsonReader>();
        services.AddSingleton<IMetadataReader, ExifMetadataReader>();

        return services.BuildServiceProvider();
    }
}
```

- [ ] **Step 2: Implement StatusCommand**

`src/SnapStack.CLI/Commands/StatusCommand.cs`:
```csharp
using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.Data;
using SnapStack.Data.Repositories;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class StatusCommand : AsyncCommand<StatusCommand.Settings>
{
    public class Settings : CommandSettings
    {
        [CommandOption("--db <PATH>")]
        [Description("Path to SQLite database file")]
        [DefaultValue("snapstack.db")]
        public string DatabasePath { get; set; } = "snapstack.db";
    }

    public override async Task<int> ExecuteAsync(CommandContext commandContext, Settings settings)
    {
        if (!File.Exists(settings.DatabasePath))
        {
            AnsiConsole.MarkupLine("[yellow]No database found.[/] Run [blue]import[/] first.");
            return 0;
        }

        var services = new ServiceCollection();
        services.AddDbContext<SnapStackDbContext>(opts =>
            opts.UseSqlite($"Data Source={settings.DatabasePath}"));
        services.AddScoped<IPhotoRepository, PhotoRepository>();
        var provider = services.BuildServiceProvider();

        var repo = provider.GetRequiredService<IPhotoRepository>();
        var counts = await repo.GetCountByStatusAsync();

        var table = new Table();
        table.AddColumn("Status");
        table.AddColumn(new TableColumn("Count").RightAligned());

        foreach (var (status, count) in counts.OrderBy(c => c.Key))
            table.AddRow(status.ToString(), count.ToString());

        table.AddRow("[bold]Total[/]", $"[bold]{counts.Values.Sum()}[/]");

        AnsiConsole.Write(table);
        return 0;
    }
}
```

- [ ] **Step 3: Wire up Program.cs**

`src/SnapStack.CLI/Program.cs`:
```csharp
using SnapStack.CLI.Commands;
using Spectre.Console.Cli;

var app = new CommandApp();

app.Configure(config =>
{
    config.SetApplicationName("snap-stack");

    config.AddCommand<ImportCommand>("import")
        .WithDescription("Import photos from a Google Takeout export folder");

    config.AddCommand<StatusCommand>("status")
        .WithDescription("Show current processing status");
});

return await app.RunAsync(args);
```

- [ ] **Step 4: Verify the CLI builds and shows help**

```bash
dotnet run --project src/SnapStack.CLI/ -- --help
```

Expected: Shows `snap-stack` with `import` and `status` commands.

```bash
dotnet run --project src/SnapStack.CLI/ -- import --help
```

Expected: Shows `--input`, `--db`, `--verbose` options.

- [ ] **Step 5: Commit**

```bash
git add src/SnapStack.CLI/
git commit -m "feat: add CLI with import and status commands using Spectre.Console"
```

---

## Task 11: Integration Smoke Test

- [ ] **Step 1: Run full test suite**

```bash
dotnet test SnapStack.sln --verbosity normal
```

Expected: All tests pass (6 data + 3 pipeline + 4 json reader + 2 exif + 3 hasher + 3 geocoder + 4 import step = 25 tests).

- [ ] **Step 2: Manual smoke test with a small Takeout folder**

Create a small test directory with a few JPEG files and JSON sidecars, then run:

```bash
dotnet run --project src/SnapStack.CLI/ -- import --input path/to/test/photos --db test.db
dotnet run --project src/SnapStack.CLI/ -- status --db test.db
```

Expected: Photos are imported, status shows counts.

- [ ] **Step 3: Final commit if any fixes were needed**

```bash
git add -A
git commit -m "chore: integration fixes from smoke testing"
```

---

## Summary

After completing all tasks, the project will have:
- Full .NET 10 solution with 8 source projects and 3 test projects
- Core models, enums, pipeline engine with tests
- EF Core + SQLite data layer with repository pattern and tests
- Import pipeline: JSON sidecar reader, EXIF reader, file hasher, reverse geocoder — all tested
- Working CLI with `import` and `status` commands
- ~25 unit tests covering all components

**Next plan:** Phase 2 will cover the Organize and Deduplicate layers.
