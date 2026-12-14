using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SnapStack.Core.Configuration;
using SnapStack.Core.Models;
using SnapStack.Core.Pipeline;
using SnapStack.Data.Repositories;

namespace SnapStack.Export;

/// <summary>Copies (or hard-links) photos into the output folder; the source library is never modified.</summary>
public class ExportStep : IPipelineStep
{
    private const string TempSuffix = ".snapstack-tmp";

    public string Name => "Export";

    public async Task ExecuteAsync(PipelineContext context, CancellationToken ct)
    {
        var options = context.Options;
        var outputRoot = options.OutputPath
            ?? throw new InvalidOperationException("OutputPath is required for export.");

        var repo = context.Services.GetRequiredService<IPhotoRepository>();
        var logger = context.Services.GetService<ILogger<ExportStep>>() ?? NullLogger<ExportStep>.Instance;

        // Already-exported photos are decided again, so a re-run with different thresholds (or after a later
        // import changed the duplicate groups) moves the ones whose outcome changed.
        var photos = await repo.GetByStatusesAsync([PhotoStatus.Deduplicated, PhotoStatus.Exported], ct);
        EnsureOutsideLibrary(outputRoot, photos);

        // The outcomes in the database describe the folder this database last exported to. A folder without the
        // marker has never been exported to, so nothing in it can be relied on and every photo is placed.
        var markerPath = Path.Combine(outputRoot, SnapStackOptions.OutputMarkerFileName);
        var isNewFolder = !File.Exists(markerPath);

        Directory.CreateDirectory(outputRoot);
        await File.WriteAllTextAsync(markerPath, "SnapStack export folder. Import skips folders containing this file.", ct);

        await ParallelBatchRunner.RunAsync<PhotoRecord, PhotoRecord>(
            photos,
            (photo, token) => ValueTask.FromResult(Export(photo, outputRoot, isNewFolder, options, logger, token)),
            (batch, token) => repo.UpdateRangeAsync(batch, token),
            new ParallelBatchOptions("Exporting", options.MaxParallelism, Progress: context.Progress),
            ct);

        RebuildHighlights(photos, outputRoot, options, logger, ct);
    }

    // An output folder that holds photos of the library would put the marker (which makes Import skip the folder)
    // and export's renames and deletes inside the library. An output folder inside the library is fine.
    private static void EnsureOutsideLibrary(string outputRoot, IEnumerable<PhotoRecord> photos)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(outputRoot)) + Path.DirectorySeparatorChar;
        var inside = photos.FirstOrDefault(p => Path.GetFullPath(p.OriginalPath).StartsWith(root, StringComparison.OrdinalIgnoreCase));
        if (inside is not null)
            throw new InvalidOperationException(
                $"The output folder {outputRoot} contains photos of the library (for example {inside.OriginalPath}). Choose a folder outside the photos, or a new folder inside them.");
    }

    // Rebuilt from scratch every run: it is a starting point derived from the album, not a place to curate, so it
    // follows the album when thresholds or groups change. Only photos still in the album are picked: one the user
    // deleted from it stays out of the highlights too.
    private static void RebuildHighlights(IEnumerable<PhotoRecord> photos, string outputRoot, SnapStackOptions options,
        ILogger logger, CancellationToken ct)
    {
        var highlightsRoot = Path.Combine(outputRoot, ExportPlanner.HighlightsFolder);
        try
        {
            if (Directory.Exists(highlightsRoot))
                Directory.Delete(highlightsRoot, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not clear {Folder} (is a file in it open?); highlights were not updated", highlightsRoot);
            return;
        }

        var picks = HighlightPicker.Pick(photos.Where(p =>
            p is { ExportOutcome: ExportOutcome.Kept, OutputPath: not null } && File.Exists(Path.Combine(outputRoot, p.OutputPath))));
        var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = options.MaxParallelism, CancellationToken = ct };
        Parallel.ForEach(picks, parallelOptions, photo =>
        {
            try
            {
                Place(photo.OriginalPath, Path.Combine(highlightsRoot, photo.OutputPath!), options.LinkInsteadOfCopy);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Could not add {Path} to the highlights", photo.OriginalPath);
            }
        });
    }

    // A photo that fails to copy keeps its previous state, so the next run retries it.
    private static PhotoRecord? Export(PhotoRecord photo, string outputRoot, bool isNewFolder, SnapStackOptions options, ILogger logger, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var albumPath = photo.OutputPath;
        if (albumPath is null)
        {
            logger.LogWarning("Skipping {Path}: it has no album folder; run organize again", photo.OriginalPath);
            return null;
        }

        try
        {
            var outcome = ExportPlanner.Decide(photo, options.MinSharpness, options.MinLongEdge);
            var previous = isNewFolder ? ExportOutcome.None : photo.ExportOutcome;

            // An unchanged outcome means the file was placed by an earlier run. It is left alone even if it is
            // gone: deleting files from the output is how the album gets picked, and a re-run must not undo that.
            if (outcome != previous)
            {
                var previousPath = ExportPlanner.RelativePath(previous, albumPath);
                var newPath = ExportPlanner.RelativePath(outcome, albumPath);

                if (newPath is not null)
                    Place(photo.OriginalPath, Path.Combine(outputRoot, newPath), options.LinkInsteadOfCopy);
                if (previousPath is not null)
                    DeleteIfPresent(Path.Combine(outputRoot, previousPath));
            }

            photo.ExportOutcome = outcome;
            photo.Status = PhotoStatus.Exported;
            return photo;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not export {Path}; it will be retried on the next run", photo.OriginalPath);
            return null;
        }
    }

    // Written under a temporary name and renamed into place, so an interrupted copy never leaves a truncated
    // photo behind. Whatever sits at the destination is replaced as a name, never written into: it could be a
    // hard link from an earlier --link run, and writing into that would overwrite a source photo.
    private static void Place(string source, string destination, bool link)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

        var temp = destination + TempSuffix;
        File.Delete(temp);

        if (link)
            HardLink.Create(temp, source);
        else
            File.Copy(source, temp);

        File.Move(temp, destination, overwrite: true);
    }

    // File.Delete tolerates a missing file but not a missing folder, and people do delete _rejected after a review.
    private static void DeleteIfPresent(string path)
    {
        if (File.Exists(path))
            File.Delete(path);
    }
}
