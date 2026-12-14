using ImageMagick;
using SnapStack.Deduplicate.Analysis;
using SnapStack.Deduplicate.Hashing;

namespace SnapStack.Deduplicate.Tests.Analysis;

public class ImageAnalyzerTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"snapstack_analysis_{Guid.NewGuid()}");

    public ImageAnalyzerTests() => Directory.CreateDirectory(_tempDir);

    [Fact]
    public void Analyze_SameFileTwice_GivesSameResult()
    {
        var path = Save(CreateScene(), "scene.png");

        Assert.Equal(ImageAnalyzer.Analyze(path), ImageAnalyzer.Analyze(path));
    }

    [Fact]
    public void Analyze_DownsizedJpegResave_IsNearDuplicate()
    {
        using var scene = CreateScene();
        var original = Save(scene, "original.png");
        scene.Resize(320, 0);
        scene.Quality = 60;
        var resave = Save(scene, "resave.jpg");

        Assert.InRange(Distance(original, resave), 0, 4);
    }

    [Fact]
    public void Analyze_RotatedWithExifOrientation_MatchesUpright()
    {
        using var scene = CreateScene();
        var upright = Save(scene, "upright.jpg");

        // Stored pixels turned 90° counter-clockwise; the orientation tag tells viewers to turn them back.
        scene.Rotate(270);
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.Orientation, (ushort)6);
        scene.SetProfile(exif);
        scene.Orientation = Orientation.RightTop;
        var rotated = Save(scene, "rotated.jpg");

        Assert.InRange(Distance(upright, rotated), 0, 2);
    }

    [Fact]
    public void Analyze_DifferentScenes_AreFarApart()
    {
        using var scene = CreateScene();
        var original = Save(scene, "original.png");
        scene.Flop();
        var mirrored = Save(scene, "mirrored.png");

        Assert.True(Distance(original, mirrored) > 20);
    }

    [Fact]
    public void Analyze_BlurredCopy_ScoresFarLowerSharpnessButSameHash()
    {
        using var scene = CreateScene();
        var sharp = Save(scene, "sharp.png");
        scene.GaussianBlur(0, 6);
        var blurred = Save(scene, "blurred.png");

        Assert.True(ImageAnalyzer.Analyze(sharp).Sharpness > 10 * ImageAnalyzer.Analyze(blurred).Sharpness);
        Assert.InRange(Distance(sharp, blurred), 0, 4);
    }

    [Fact]
    public void Analyze_ContentWithWrongExtension_IsStillDecoded()
    {
        var png = Save(CreateScene(), "scene.png");
        var mislabelled = Path.Combine(_tempDir, "phone.heic");
        File.Copy(png, mislabelled);

        Assert.Equal(ImageAnalyzer.Analyze(png), ImageAnalyzer.Analyze(mislabelled));
    }

    [Fact]
    public void Analyze_CorruptFile_Throws()
    {
        var path = Path.Combine(_tempDir, "corrupt.jpg");
        File.WriteAllBytes(path, [0x01, 0x02, 0x03, 0x04]);

        Assert.ThrowsAny<MagickException>(() => ImageAnalyzer.Analyze(path));
    }

    private int Distance(string path1, string path2) => PerceptualHasher.HammingDistance(
        ImageAnalyzer.Analyze(path1).PerceptualHash, ImageAnalyzer.Analyze(path2).PerceptualHash);

    private string Save(MagickImage image, string name)
    {
        var path = Path.Combine(_tempDir, name);
        image.Write(path);
        return path;
    }

    // Plasma has structure at every scale and no symmetry, so mirrored or rotated versions hash differently;
    // the fixed seed keeps it identical from run to run.
    private static MagickImage CreateScene()
    {
        var settings = new MagickReadSettings { Width = 640, Height = 480 };
        settings.SetDefine("seed", "7");
        MagickNET.SetRandomSeed(7);
        return new MagickImage("plasma:fractal", settings);
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);
}
