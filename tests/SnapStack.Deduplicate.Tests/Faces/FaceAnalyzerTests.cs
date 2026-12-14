using ImageMagick;
using ImageMagick.Drawing;
using SnapStack.Deduplicate.Faces;

namespace SnapStack.Deduplicate.Tests.Faces;

public class FaceAnalyzerTests : IDisposable
{
    // Public-domain NASA portrait (see Fixtures/README.md): one face, looking at the camera, eyes open.
    private static readonly string Portrait = Path.Combine(AppContext.BaseDirectory, "Faces", "Fixtures", "neil-armstrong-nasa-public-domain.jpg");

    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"snapstack_faces_{Guid.NewGuid()}");
    private readonly FaceAnalyzer _analyzer = new();

    public FaceAnalyzerTests() => Directory.CreateDirectory(_tempDir);

    [Fact]
    public void Analyze_PortraitWithOpenEyes_CountsOneOpenFace()
    {
        Assert.Equal(new FaceAnalysis(1, 0), _analyzer.Analyze(Portrait));
    }

    [Fact]
    public void Analyze_PortraitWithEyesCovered_CountsOneClosedFace()
    {
        using var image = new MagickImage(Portrait);
        var skin = image.GetPixels().GetPixel(590, 250)!.ToColor()!;
        new Drawables().FillColor(skin).StrokeColor(skin).Rectangle(515, 285, 670, 330).Draw(image);
        var path = Path.Combine(_tempDir, "covered.jpg");
        image.Write(path);

        Assert.Equal(new FaceAnalysis(0, 1), _analyzer.Analyze(path));
    }

    [Fact]
    public void Analyze_SidewaysPixelsWithExifOrientation_StillFindsTheFace()
    {
        using var image = new MagickImage(Portrait);
        image.Rotate(270);
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.Orientation, (ushort)6);
        image.SetProfile(exif);
        image.Orientation = Orientation.RightTop;
        var path = Path.Combine(_tempDir, "sideways.jpg");
        image.Write(path);

        Assert.Equal(new FaceAnalysis(1, 0), _analyzer.Analyze(path));
    }

    [Fact]
    public void Analyze_PhotoWithoutFaces_CountsNoEyes()
    {
        using var image = new MagickImage("gradient:skyblue-darkgreen", 1200, 800);
        var path = Path.Combine(_tempDir, "landscape.jpg");
        image.Write(path);

        Assert.Equal(new FaceAnalysis(0, 0), _analyzer.Analyze(path));
    }

    [Fact]
    public void Analyze_GrayscaleJpeg_IsReadAsRgb()
    {
        using var image = new MagickImage("gradient:white-black", 800, 600);
        image.ColorType = ColorType.Grayscale;
        var path = Path.Combine(_tempDir, "gray.jpg");
        image.Write(path);

        Assert.Equal(new FaceAnalysis(0, 0), _analyzer.Analyze(path));
    }

    [Fact]
    public void From_BothEyesClearlyOpen_CountsOpenFace()
    {
        Assert.Equal(new FaceAnalysis(1, 0), FaceAnalysis.From([new FaceEyes(0.97f, 0.99f)]));
    }

    [Fact]
    public void From_BothEyesClearlyClosed_CountsClosedFace()
    {
        Assert.Equal(new FaceAnalysis(0, 1), FaceAnalysis.From([new FaceEyes(0.02f, 0.05f)]));
    }

    [Theory]
    [InlineData(0.99f, 0.01f)] // turned head: the far eye is hidden
    [InlineData(0.6f, 0.7f)]   // glance down or squint
    public void From_UnclearEyes_CountsNeither(float left, float right)
    {
        Assert.Equal(new FaceAnalysis(0, 0), FaceAnalysis.From([new FaceEyes(left, right)]));
    }

    public void Dispose()
    {
        _analyzer.Dispose();
        Directory.Delete(_tempDir, recursive: true);
    }
}
