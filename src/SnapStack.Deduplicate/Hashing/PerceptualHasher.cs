using System.Numerics;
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
