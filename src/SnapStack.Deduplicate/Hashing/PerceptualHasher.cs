using System.Numerics;
using ImageMagick;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace SnapStack.Deduplicate.Hashing;

/// <summary>Difference hash (dHash): 9x8 grayscale thumbnail, one bit per horizontally adjacent pixel pair.</summary>
public static class PerceptualHasher
{
    private const int HashWidth = 9;
    private const int HashHeight = 8;

    // Decoding straight to a small size lets JPEG use scaled IDCT: far faster than a full decode and a few KB
    // of memory instead of ~50 MB per 12MP photo, which is what makes parallel hashing safe.
    private const int DecodeSize = 64;

    // ImageSharp has no HEIF decoder; Magick.NET (libheif) handles these.
    private static readonly HashSet<string> MagickOnlyExtensions = new(StringComparer.OrdinalIgnoreCase) { ".heic", ".heif" };

    private static readonly DecoderOptions ThumbnailDecoderOptions = new() { TargetSize = new Size(DecodeSize, DecodeSize) };

    public static async Task<ulong> ComputeHashAsync(string imagePath, CancellationToken ct = default)
    {
        using var image = await LoadThumbnailAsync(imagePath, ct);
        image.Mutate(x => x.AutoOrient().Resize(HashWidth, HashHeight));

        ulong hash = 0;
        var bit = 0;

        for (var y = 0; y < HashHeight; y++)
        {
            for (var x = 0; x < HashWidth - 1; x++)
            {
                if (image[x, y].PackedValue > image[x + 1, y].PackedValue)
                    hash |= 1UL << bit;

                bit++;
            }
        }

        return hash;
    }

    public static int HammingDistance(ulong hash1, ulong hash2) => BitOperations.PopCount(hash1 ^ hash2);

    private static async Task<Image<L8>> LoadThumbnailAsync(string imagePath, CancellationToken ct)
    {
        if (!MagickOnlyExtensions.Contains(Path.GetExtension(imagePath)))
        {
            try
            {
                return await Image.LoadAsync<L8>(ThumbnailDecoderOptions, imagePath, ct);
            }
            catch (UnknownImageFormatException)
            {
                // Mislabelled extension or a format ImageSharp lacks; Magick sniffs the real format.
            }
        }

        return LoadWithMagick(imagePath);
    }

    private static Image<L8> LoadWithMagick(string imagePath)
    {
        using var magick = new MagickImage(imagePath);
        magick.AutoOrient();
        magick.Thumbnail(DecodeSize, DecodeSize);
        return Image.Load<L8>(magick.ToByteArray(MagickFormat.Png));
    }
}
