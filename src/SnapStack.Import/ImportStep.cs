using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SnapStack.Core.Configuration;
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

    public async Task ExecuteAsync(PipelineContext context, CancellationToken ct)
    {
        var inputPath = context.Options.InputPath
            ?? throw new InvalidOperationException("InputPath is required for import.");

        var repo = context.Services.GetRequiredService<IPhotoRepository>();
        var metadataReaders = context.Services.GetServices<IMetadataReader>().ToList();
        var logger = context.Services.GetService<ILogger<ImportStep>>() ?? NullLogger<ImportStep>.Instance;

        if (File.Exists(Path.Combine(inputPath, SnapStackOptions.OutputMarkerFileName)))
            logger.LogWarning("{InputPath} is a SnapStack export folder ({Marker} found); nothing in it is imported",
                inputPath, SnapStackOptions.OutputMarkerFileName);

        // Skip by path, not content hash: identical copies in different folders (Takeout puts every
        // album photo in both "Photos from YYYY" and the album) must be stored so Deduplicate can group them.
        var knownPaths = await repo.GetOriginalPathsAsync(ct);
        var newFiles = EnumerateImages(inputPath).Where(path => !knownPaths.Contains(path)).ToList();
        logger.LogInformation("Found {Count} new image files under {InputPath}", newFiles.Count, inputPath);

        await ParallelBatchRunner.RunAsync<string, PhotoRecord>(
            newFiles,
            (path, token) => ImportFileAsync(path, metadataReaders, logger, token),
            (batch, token) => repo.AddRangeAsync(batch, token),
            new ParallelBatchOptions("Importing", context.Options.MaxParallelism, Progress: context.Progress),
            ct);
    }

    private static IEnumerable<string> EnumerateImages(string inputPath)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };

        // The marker's name starts with a dot, which Linux and macOS treat as hidden, and hidden files are skipped by default.
        var markerOptions = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System };
        var exportFolders = Directory.EnumerateFiles(inputPath, SnapStackOptions.OutputMarkerFileName, markerOptions)
            .Select(marker => Path.GetDirectoryName(Path.GetFullPath(marker)) + Path.DirectorySeparatorChar)
            .ToList();

        return Directory.EnumerateFiles(inputPath, "*", options)
            .Where(f => SupportedExtensions.Contains(Path.GetExtension(f)))
            .Select(Path.GetFullPath)
            .Where(f => !exportFolders.Any(folder => f.StartsWith(folder, StringComparison.OrdinalIgnoreCase)));
    }

    private static async ValueTask<PhotoRecord?> ImportFileAsync(
        string filePath, List<IMetadataReader> readers, ILogger logger, CancellationToken ct)
    {
        try
        {
            var fileHash = await FileHasher.ComputeHashAsync(filePath, ct);
            var metadata = ReadMetadata(filePath, readers, logger);

            return new PhotoRecord
            {
                Id = Guid.NewGuid(),
                OriginalPath = filePath,
                FileName = Path.GetFileName(filePath),
                FileHash = fileHash,
                FileSize = new FileInfo(filePath).Length,
                // Without a local time (EXIF) the sidecar's UTC time stands in; there is no timezone lookup, so
                // late-evening photos can land in the neighbouring day's album.
                DateTaken = metadata?.DateTaken ?? metadata?.DateTakenUtc,
                Latitude = metadata?.Latitude,
                Longitude = metadata?.Longitude,
                Width = metadata?.Width,
                Height = metadata?.Height,
                Views = metadata?.Views,
                Status = PhotoStatus.Imported
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Skipping {Path}: file could not be read", filePath);
            return null;
        }
    }

    /// <summary>Merges all readers field by field; earlier readers (Takeout JSON) win over later ones (EXIF).</summary>
    private static PhotoMetadata? ReadMetadata(string imagePath, List<IMetadataReader> readers, ILogger logger)
    {
        PhotoMetadata? merged = null;

        foreach (var reader in readers)
        {
            PhotoMetadata? metadata;
            try
            {
                metadata = reader.Read(imagePath);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "{Reader} failed for {Path}; continuing without it", reader.GetType().Name, imagePath);
                continue;
            }

            if (metadata is not null)
                merged = merged is null ? metadata : merged.MergeWith(metadata);
        }

        return merged;
    }
}
