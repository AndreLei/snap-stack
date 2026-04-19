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

    public async Task ExecuteAsync(PipelineContext context, CancellationToken ct)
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
                FileSize = new FileInfo(filePath).Length,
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
