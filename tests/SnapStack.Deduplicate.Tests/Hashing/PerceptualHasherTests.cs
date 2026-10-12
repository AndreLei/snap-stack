using MagickFormat = ImageMagick.MagickFormat;
using MagickImage = ImageMagick.MagickImage;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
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
        var imagePath = CreateGradientImage("test.png");

        var hash1 = await PerceptualHasher.ComputeHashAsync(imagePath);
        var hash2 = await PerceptualHasher.ComputeHashAsync(imagePath);

        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public async Task ComputeHashAsync_IdenticalImages_SameHash()
    {
        var path1 = CreateSolidImage("a.jpg", Color.Green);
        var path2 = CreateSolidImage("b.jpg", Color.Green);

        Assert.Equal(await PerceptualHasher.ComputeHashAsync(path1), await PerceptualHasher.ComputeHashAsync(path2));
    }

    [Fact]
    public async Task ComputeHashAsync_DifferentImages_DifferentHash()
    {
        var path1 = CreateSolidImage("a.jpg", Color.White);
        var path2 = CreateGradientImage("b.png");

        Assert.NotEqual(await PerceptualHasher.ComputeHashAsync(path1), await PerceptualHasher.ComputeHashAsync(path2));
    }

    [Fact]
    public async Task ComputeHashAsync_ResavedAsJpeg_IsNearDuplicate()
    {
        var png = CreateGradientImage("original.png");
        var jpg = Path.Combine(_tempDir, "resaved.jpg");
        using (var image = await Image.LoadAsync(png))
            await image.SaveAsJpegAsync(jpg, new SixLabors.ImageSharp.Formats.Jpeg.JpegEncoder { Quality = 60 });

        var distance = PerceptualHasher.HammingDistance(
            await PerceptualHasher.ComputeHashAsync(png), await PerceptualHasher.ComputeHashAsync(jpg));

        Assert.InRange(distance, 0, 4);
    }

    [Fact]
    public async Task ComputeHashAsync_RotatedWithExifOrientation_MatchesUpright()
    {
        var upright = CreateGradientImage("upright.png");
        var rotated = Path.Combine(_tempDir, "rotated.png");
        using (var image = await Image.LoadAsync(upright))
        {
            // Stored pixels turned 90° counter-clockwise; orientation 6 tells viewers to turn them back.
            image.Mutate(x => x.Rotate(RotateMode.Rotate270));
            image.Metadata.ExifProfile = new ExifProfile();
            image.Metadata.ExifProfile.SetValue(ExifTag.Orientation, (ushort)6);
            await image.SaveAsPngAsync(rotated);
        }

        var distance = PerceptualHasher.HammingDistance(
            await PerceptualHasher.ComputeHashAsync(upright), await PerceptualHasher.ComputeHashAsync(rotated));

        Assert.InRange(distance, 0, 2);
    }

    [Fact]
    public async Task ComputeHashAsync_FormatImageSharpCannotDecode_FallsBackToMagick()
    {
        var pcx = Path.Combine(_tempDir, "legacy.pcx");
        using (var magick = new MagickImage(CreateGradientImage("source.png")))
            await magick.WriteAsync(pcx, MagickFormat.Pcx);

        var distance = PerceptualHasher.HammingDistance(
            await PerceptualHasher.ComputeHashAsync(Path.Combine(_tempDir, "source.png")),
            await PerceptualHasher.ComputeHashAsync(pcx));

        Assert.InRange(distance, 0, 6);
    }

    [Fact]
    public async Task ComputeHashAsync_HeicExtension_DecodedThroughMagick()
    {
        // Magick.NET cannot encode HEIC, so this checks the routing with PNG content (Magick sniffs the real format).
        var source = CreateGradientImage("source.png");
        var heic = Path.Combine(_tempDir, "phone.heic");
        File.Copy(source, heic);

        var distance = PerceptualHasher.HammingDistance(
            await PerceptualHasher.ComputeHashAsync(source), await PerceptualHasher.ComputeHashAsync(heic));

        Assert.InRange(distance, 0, 6);
    }

    [Fact]
    public async Task ComputeHashAsync_CorruptFile_Throws()
    {
        var path = Path.Combine(_tempDir, "corrupt.jpg");
        await File.WriteAllBytesAsync(path, [0x01, 0x02, 0x03, 0x04]);

        await Assert.ThrowsAnyAsync<Exception>(() => PerceptualHasher.ComputeHashAsync(path));
    }

    [Fact]
    public void HammingDistance_IdenticalHashes_ReturnsZero()
    {
        Assert.Equal(0, PerceptualHasher.HammingDistance(0UL, 0UL));
    }

    [Fact]
    public void HammingDistance_CompletelyDifferent_Returns64()
    {
        Assert.Equal(64, PerceptualHasher.HammingDistance(0UL, ulong.MaxValue));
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
        // Diagonal-ish gradient with a bright block in one corner, so rotations and flips produce different hashes.
        var path = Path.Combine(_tempDir, name);
        using var image = new Image<Rgba32>(160, 120);
        for (var x = 0; x < 160; x++)
            for (var y = 0; y < 120; y++)
                image[x, y] = x < 40 && y < 30
                    ? new Rgba32(255, 255, 255)
                    : new Rgba32((byte)(x * 255 / 160), (byte)(y * 255 / 120), (byte)((x * y) % 256));
        image.SaveAsPng(path);
        return path;
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
