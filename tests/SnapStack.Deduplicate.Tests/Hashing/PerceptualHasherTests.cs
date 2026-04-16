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
        var imagePath = CreateSolidImage("test.jpg", Color.Red);

        var hash1 = await PerceptualHasher.ComputeHashAsync(imagePath);
        var hash2 = await PerceptualHasher.ComputeHashAsync(imagePath);

        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public async Task ComputeHashAsync_Returns16CharHexString()
    {
        var imagePath = CreateSolidImage("test.jpg", Color.Blue);

        var hash = await PerceptualHasher.ComputeHashAsync(imagePath);

        Assert.Equal(16, hash.Length);
        Assert.True(hash.All(c => "0123456789abcdef".Contains(c)));
    }

    [Fact]
    public async Task ComputeHashAsync_IdenticalImages_SameHash()
    {
        var path1 = CreateSolidImage("a.jpg", Color.Green);
        var path2 = CreateSolidImage("b.jpg", Color.Green);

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

    private string CreateSolidImage(string name, Color color)
    {
        var path = Path.Combine(_tempDir, name);
        using var image = new Image<Rgba32>(100, 100, color);
        image.SaveAsJpeg(path);
        return path;
    }

    private string CreateGradientImage(string name)
    {
        // Right-to-left decreasing gradient so left > right holds across columns,
        // producing a non-zero dHash that differs from a solid-color image.
        var path = Path.Combine(_tempDir, name);
        using var image = new Image<Rgba32>(100, 100);
        for (var x = 0; x < 100; x++)
            for (var y = 0; y < 100; y++)
                image[x, y] = new Rgba32((byte)(200 - x * 2), (byte)(200 - y * 2), 128);
        image.SaveAsPng(path);
        return path;
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
