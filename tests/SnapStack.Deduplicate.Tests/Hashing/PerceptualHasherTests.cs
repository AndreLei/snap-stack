using SnapStack.Deduplicate.Hashing;

namespace SnapStack.Deduplicate.Tests.Hashing;

public class PerceptualHasherTests
{
    private const int Width = 360;
    private const int Height = 240;

    [Fact]
    public void ComputeHash_FlatImage_IsZero()
        => Assert.Equal(0UL, Hash((_, _) => 128));

    [Fact]
    public void ComputeHash_BrightnessFallingLeftToRight_SetsEveryBit()
        => Assert.Equal(ulong.MaxValue, Hash((x, _) => (byte)(255 - x * 255 / Width)));

    [Fact]
    public void ComputeHash_BrightnessRisingLeftToRight_IsZero()
        => Assert.Equal(0UL, Hash((x, _) => (byte)(x * 255 / Width)));

    [Fact]
    public void ComputeHash_SameImageAtAnotherSize_IsNearlyIdentical()
    {
        var large = Hash(Scene, Width, Height);
        var small = Hash((x, y) => Scene(x * 2, y * 2), Width / 2, Height / 2);

        Assert.Equal(large, small);
    }

    [Fact]
    public void ComputeHash_MirroredImage_IsFarAway()
    {
        var original = Hash(Scene);
        var mirrored = Hash((x, y) => Scene(Width - 1 - x, y));

        Assert.True(PerceptualHasher.HammingDistance(original, mirrored) > 20);
    }

    [Fact]
    public void ComputeHash_ImageSmallerThanHashGrid_Throws()
        => Assert.Throws<ArgumentException>(() => PerceptualHasher.ComputeHash(new byte[8 * 7], width: 8, height: 7));

    [Theory]
    [InlineData(0UL)]
    [InlineData(ulong.MaxValue)]
    [InlineData(0xF0F0F0F0F0F0F0F0UL)] // one step per row: a smooth left-to-right gradient
    public void IsDistinctive_BlankOrGradientHash_IsFalse(ulong hash)
        => Assert.False(PerceptualHasher.IsDistinctive(hash));

    [Fact]
    public void IsDistinctive_HashOfAStructuredImage_IsTrue()
        => Assert.True(PerceptualHasher.IsDistinctive(Hash(Scene)));

    [Fact]
    public void HammingDistance_IdenticalHashes_ReturnsZero()
        => Assert.Equal(0, PerceptualHasher.HammingDistance(0UL, 0UL));

    [Fact]
    public void HammingDistance_CompletelyDifferent_Returns64()
        => Assert.Equal(64, PerceptualHasher.HammingDistance(0UL, ulong.MaxValue));

    // A 9x8 mosaic of blocks with unrelated brightness, lined up with the hash grid.
    private static byte Scene(int x, int y) => (byte)((x / 40 * 97 + y / 30 * 61 + x / 40 * (y / 30) * 29) % 256);

    private static ulong Hash(Func<int, int, byte> value, int width = Width, int height = Height)
    {
        var pixels = new byte[width * height];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                pixels[y * width + x] = value(x, y);

        return PerceptualHasher.ComputeHash(pixels, width, height);
    }
}
