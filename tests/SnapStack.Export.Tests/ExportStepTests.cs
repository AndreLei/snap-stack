using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.Core.Configuration;
using SnapStack.Core.Models;
using SnapStack.Core.Pipeline;
using SnapStack.Data;
using SnapStack.Data.Repositories;

namespace SnapStack.Export.Tests;

public class ExportStepTests : IDisposable
{
    private readonly string _sourceDir;
    private readonly string _outputDir;
    private readonly SqliteConnection _connection;
    private readonly SnapStackDbContext _db;
    private readonly ServiceProvider _serviceProvider;

    public ExportStepTests()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"snapstack_export_{Guid.NewGuid()}");
        _sourceDir = Path.Combine(tempDir, "source");
        _outputDir = Path.Combine(tempDir, "output");
        Directory.CreateDirectory(_sourceDir);

        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _db = new SnapStackDbContext(new DbContextOptionsBuilder<SnapStackDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();

        var services = new ServiceCollection();
        services.AddSingleton<IPhotoRepository>(new PhotoRepository(_db));
        _serviceProvider = services.BuildServiceProvider();
    }

    [Fact]
    public async Task ExecuteAsync_SortsPhotosIntoAlbumAndRejectedFolders()
    {
        await SeedAsync(
            CreatePhoto("keep.jpg", sharpness: 400),
            CreatePhoto("blurry.jpg", sharpness: 20),
            CreatePhoto("similar.jpg", sharpness: 400, DuplicateKind.Similar),
            CreatePhoto("copy.jpg", sharpness: 400, DuplicateKind.Exact));

        await RunAsync();

        Assert.Equal(
            [
                SnapStackOptions.OutputMarkerFileName,
                Path.Combine("_rejected", "blurry", "album", "blurry.jpg"),
                Path.Combine("_rejected", "similar", "album", "similar.jpg"),
                Path.Combine("album", "keep.jpg")
            ],
            ExportedFiles());

        var photos = await LoadAllAsync();
        Assert.All(photos, p => Assert.Equal(PhotoStatus.Exported, p.Status));
        Assert.Equal(ExportOutcome.Kept, photos.Single(p => p.FileName == "keep.jpg").ExportOutcome);
        Assert.Equal(ExportOutcome.ExactCopy, photos.Single(p => p.FileName == "copy.jpg").ExportOutcome);
    }

    [Fact]
    public async Task ExecuteAsync_CopiesContentAndLeavesSourceInPlace()
    {
        var photo = CreatePhoto("keep.jpg", sharpness: 400);
        await SeedAsync(photo);

        await RunAsync();

        Assert.True(File.Exists(photo.OriginalPath));
        Assert.Equal("keep.jpg", await File.ReadAllTextAsync(Path.Combine(_outputDir, "album", "keep.jpg")));
    }

    [Fact]
    public async Task ExecuteAsync_LinkMode_OutputSharesContentWithSource()
    {
        var photo = CreatePhoto("keep.jpg", sharpness: 400);
        await SeedAsync(photo);

        await RunAsync(link: true);
        await RunAsync(link: true);

        var exported = Path.Combine(_outputDir, "album", "keep.jpg");
        Assert.Equal("keep.jpg", await File.ReadAllTextAsync(exported));
        await File.AppendAllTextAsync(photo.OriginalPath, "+");
        Assert.Equal("keep.jpg+", await File.ReadAllTextAsync(exported));
    }

    [Fact]
    public async Task ExecuteAsync_CopyModeAfterLinkMode_NeverWritesIntoTheSourceFile()
    {
        // A fresh database pointed at an old output folder: another photo's hard link sits at the destination.
        var other = Path.Combine(_sourceDir, "other.jpg");
        await File.WriteAllTextAsync(other, "other photo");
        Directory.CreateDirectory(Path.Combine(_outputDir, "album"));
        HardLinkForTest(Path.Combine(_outputDir, "album", "keep.jpg"), other);
        await SeedAsync(CreatePhoto("keep.jpg", sharpness: 400));

        await RunAsync();

        Assert.Equal("other photo", await File.ReadAllTextAsync(other));
        Assert.Equal("keep.jpg", await File.ReadAllTextAsync(Path.Combine(_outputDir, "album", "keep.jpg")));
    }

    [Fact]
    public async Task ExecuteAsync_FileDeletedFromOutput_IsNotBroughtBackByRerun()
    {
        await SeedAsync(CreatePhoto("keep.jpg", sharpness: 400));
        await RunAsync();
        File.Delete(Path.Combine(_outputDir, "album", "keep.jpg"));

        await RunAsync();

        Assert.Equal([SnapStackOptions.OutputMarkerFileName], ExportedFiles());
        Assert.False(File.Exists(Path.Combine(_outputDir, ExportPlanner.HighlightsFolder, "album", "keep.jpg")));
    }

    [Fact]
    public async Task ExecuteAsync_OutputFolderContainsLibraryPhotos_RefusesBeforeWritingAnything()
    {
        await SeedAsync(CreatePhoto("keep.jpg", sharpness: 400));

        await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(outputDir: _sourceDir));

        Assert.False(File.Exists(Path.Combine(_sourceDir, SnapStackOptions.OutputMarkerFileName)));
    }

    [Fact]
    public async Task ExecuteAsync_NewOutputFolder_PlacesPhotosAlreadyExportedElsewhere()
    {
        await SeedAsync(CreatePhoto("keep.jpg", sharpness: 400), CreatePhoto("soft.jpg", sharpness: 50));
        await RunAsync();
        var secondOutput = _outputDir + "_second";

        try
        {
            await RunAsync(outputDir: secondOutput);

            Assert.True(File.Exists(Path.Combine(secondOutput, "album", "keep.jpg")));
            Assert.True(File.Exists(Path.Combine(secondOutput, "_rejected", "blurry", "album", "soft.jpg")));
        }
        finally
        {
            Directory.Delete(secondOutput, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_LinksHighlightsOfKeptPhotos()
    {
        var favourite = CreatePhoto("favourite.jpg", sharpness: 400);
        favourite.Views = 30;
        await SeedAsync(favourite, CreatePhoto("other.jpg", sharpness: 400), CreatePhoto("soft.jpg", sharpness: 50));

        await RunAsync();

        // Two kept photos in the folder: ceil(sqrt(2)) = 2 highlights; the blurry one is not a candidate.
        var highlights = Path.Combine(_outputDir, ExportPlanner.HighlightsFolder, "album");
        Assert.Equal(["favourite.jpg", "other.jpg"], Directory.GetFiles(highlights).Select(Path.GetFileName).Order());
    }

    [Fact]
    public async Task ExecuteAsync_Rerun_RebuildsHighlightsFromCurrentAlbum()
    {
        await SeedAsync(CreatePhoto("soft.jpg", sharpness: 150));
        await RunAsync(minSharpness: 100);

        await RunAsync(minSharpness: 200);

        Assert.False(Directory.Exists(Path.Combine(_outputDir, ExportPlanner.HighlightsFolder, "album")));
    }

    [Fact]
    public async Task ExecuteAsync_RejectedFolderDeletedBeforeThresholdChange_PhotoStillMoves()
    {
        await SeedAsync(CreatePhoto("soft.jpg", sharpness: 150));
        await RunAsync(minSharpness: 200);
        Directory.Delete(Path.Combine(_outputDir, "_rejected"), recursive: true);

        await RunAsync(minSharpness: 100);

        Assert.Equal(ExportOutcome.Kept, Assert.Single(await LoadAllAsync()).ExportOutcome);
        Assert.Equal([SnapStackOptions.OutputMarkerFileName, Path.Combine("album", "soft.jpg")], ExportedFiles());
    }

    [Fact]
    public async Task ExecuteAsync_SkipsPhotosNotYetDeduplicated()
    {
        var photo = CreatePhoto("early.jpg", sharpness: 400);
        photo.Status = PhotoStatus.Organized;
        await SeedAsync(photo);

        await RunAsync();

        Assert.Equal([SnapStackOptions.OutputMarkerFileName], ExportedFiles());
        Assert.Equal(PhotoStatus.Organized, Assert.Single(await LoadAllAsync()).Status);
    }

    [Fact]
    public async Task ExecuteAsync_MissingSourceFile_LeavesPhotoForRetry()
    {
        var photo = CreatePhoto("gone.jpg", sharpness: 400);
        File.Delete(photo.OriginalPath);
        await SeedAsync(photo);

        await RunAsync();

        var updated = Assert.Single(await LoadAllAsync());
        Assert.Equal(PhotoStatus.Deduplicated, updated.Status);
        Assert.Equal(ExportOutcome.None, updated.ExportOutcome);
    }

    [Fact]
    public async Task ExecuteAsync_RerunWithHigherThreshold_MovesExportedPhotoToRejected()
    {
        await SeedAsync(CreatePhoto("soft.jpg", sharpness: 150));
        await RunAsync(minSharpness: 100);

        await RunAsync(minSharpness: 200);

        Assert.Equal(ExportOutcome.Blurry, Assert.Single(await LoadAllAsync()).ExportOutcome);
        Assert.Equal(
            [SnapStackOptions.OutputMarkerFileName, Path.Combine("_rejected", "blurry", "album", "soft.jpg")],
            ExportedFiles());
    }

    private async Task SeedAsync(params PhotoRecord[] photos)
    {
        _db.Photos.AddRange(photos);
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
    }

    private Task RunAsync(double minSharpness = 100, bool link = false, string? outputDir = null) => new ExportStep().ExecuteAsync(new PipelineContext
    {
        Options = new SnapStackOptions
        {
            DatabasePath = ":memory:", OutputPath = outputDir ?? _outputDir, MinSharpness = minSharpness, LinkInsteadOfCopy = link
        },
        Services = _serviceProvider
    }, CancellationToken.None);

    // Goes through the step itself so the test needs no second hard-link implementation.
    private void HardLinkForTest(string linkPath, string existingFile)
    {
        var scratchOutput = Path.Combine(Path.GetDirectoryName(_sourceDir)!, "scratch");
        var photo = new PhotoRecord
        {
            Id = Guid.NewGuid(), OriginalPath = existingFile, FileName = "x", FileHash = "x",
            OutputPath = "linked", Sharpness = 400, Status = PhotoStatus.Deduplicated
        };
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        using var db = new SnapStackDbContext(new DbContextOptionsBuilder<SnapStackDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Photos.Add(photo);
        db.SaveChanges();
        db.ChangeTracker.Clear();
        using var provider = new ServiceCollection().AddSingleton<IPhotoRepository>(new PhotoRepository(db)).BuildServiceProvider();
        new ExportStep().ExecuteAsync(new PipelineContext
        {
            Options = new SnapStackOptions { DatabasePath = ":memory:", OutputPath = scratchOutput, LinkInsteadOfCopy = true },
            Services = provider
        }, CancellationToken.None).GetAwaiter().GetResult();
        File.Move(Path.Combine(scratchOutput, "linked"), linkPath);
    }

    private Task<List<PhotoRecord>> LoadAllAsync() => _db.Photos.AsNoTracking().ToListAsync();

    // Highlights are a derived second copy with tests of their own; leaving them out keeps the album assertions readable.
    private List<string> ExportedFiles() => Directory.Exists(_outputDir)
        ? Directory.EnumerateFiles(_outputDir, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(_outputDir, f))
            .Where(f => !f.StartsWith(ExportPlanner.HighlightsFolder + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToList()
        : [];

    private PhotoRecord CreatePhoto(string fileName, double sharpness, DuplicateKind kind = DuplicateKind.None)
    {
        var path = Path.Combine(_sourceDir, fileName);
        File.WriteAllText(path, fileName);

        return new PhotoRecord
        {
            Id = Guid.NewGuid(),
            OriginalPath = path,
            FileName = fileName,
            FileHash = fileName,
            OutputPath = Path.Combine("album", fileName),
            Sharpness = sharpness,
            DuplicateKind = kind,
            IsPreferred = kind == DuplicateKind.None,
            Status = PhotoStatus.Deduplicated
        };
    }

    public void Dispose()
    {
        _serviceProvider.Dispose();
        _db.Dispose();
        _connection.Dispose();
        Directory.Delete(Path.GetDirectoryName(_sourceDir)!, recursive: true);
    }
}
