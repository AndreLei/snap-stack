using System.Numerics;

namespace SnapStack.Deduplicate.Hashing;

/// <summary>Difference hash (dHash): the image averaged down to 9x8 cells, one bit per horizontally adjacent pair.</summary>
public static class PerceptualHasher
{
    private const int HashWidth = 9;
    private const int HashHeight = 8;
    private const int MinChangesAlongRows = 12;

    /// <param name="luminance">Row-major 8-bit grayscale pixels.</param>
    public static ulong ComputeHash(ReadOnlySpan<byte> luminance, int width, int height)
    {
        if (width < HashWidth || height < HashHeight)
            throw new ArgumentException($"Image of {width}x{height} is too small to hash.");

        Span<double> cells = stackalloc double[HashWidth * HashHeight];
        for (var cy = 0; cy < HashHeight; cy++)
            for (var cx = 0; cx < HashWidth; cx++)
                cells[cy * HashWidth + cx] = CellAverage(luminance, width,
                    left: cx * width / HashWidth, right: (cx + 1) * width / HashWidth,
                    top: cy * height / HashHeight, bottom: (cy + 1) * height / HashHeight);

        ulong hash = 0;
        var bit = 0;
        for (var cy = 0; cy < HashHeight; cy++)
        {
            for (var cx = 0; cx < HashWidth - 1; cx++)
            {
                if (cells[cy * HashWidth + cx] > cells[cy * HashWidth + cx + 1])
                    hash |= 1UL << bit;

                bit++;
            }
        }

        return hash;
    }

    public static int HammingDistance(ulong hash1, ulong hash2) => BitOperations.PopCount(hash1 ^ hash2);

    /// <summary>
    /// False for hashes of images with no real structure at hash scale: blank or black frames, a sheet of
    /// paper, a screen. Their rows come out as all zeros, all ones or a single step, and such hashes match
    /// each other whatever the photos show. Measured on 3,088 real photos: 99% had 12 or more bit changes
    /// along their rows; every false match between unrelated photos involved hashes with 9 or fewer.
    /// </summary>
    public static bool IsDistinctive(ulong hash)
    {
        const ulong pairsWithinRows = 0x7F7F7F7F7F7F7F7F;
        var changesAlongRows = BitOperations.PopCount((hash ^ (hash >> 1)) & pairsWithinRows);
        return changesAlongRows >= MinChangesAlongRows;
    }

    private static double CellAverage(ReadOnlySpan<byte> luminance, int stride, int left, int right, int top, int bottom)
    {
        long sum = 0;
        for (var y = top; y < bottom; y++)
            for (var x = left; x < right; x++)
                sum += luminance[y * stride + x];

        return (double)sum / ((right - left) * (bottom - top));
    }
}
