using ImageMagick;
using SnapStack.Deduplicate.Hashing;
using SnapStack.Deduplicate.Quality;

namespace SnapStack.Deduplicate.Analysis;

public readonly record struct ImageAnalysis(ulong PerceptualHash, double Sharpness);

/// <summary>Decodes a photo once, at reduced size, and derives everything Deduplicate needs from those pixels.</summary>
public static class ImageAnalyzer
{
    // Blur is judged at print-relevant scale: softness that disappears at ~1000px is invisible in an album print,
    // and a fixed size makes scores comparable between a 48MP original and a 2MP messenger copy.
    private const uint AnalysisSize = 1024;

    // Photos are analyzed in parallel by the caller; ImageMagick's own worker threads on top of that
    // only make the threads fight each other.
    static ImageAnalyzer() => ResourceLimits.Thread = 1;

    public static ImageAnalysis Analyze(string imagePath)
    {
        // The size hint lets the JPEG decoder downscale while decoding: several times faster than a full decode
        // and a few MB instead of ~50 MB per 12MP photo, which is what makes parallel analysis safe.
        var settings = new MagickReadSettings();
        settings.SetDefine(MagickFormat.Jpeg, "size", $"{AnalysisSize}x{AnalysisSize}");

        using var image = new MagickImage(imagePath, settings);

        // Phones store sideways pixels plus an orientation tag; without this a rotated copy would not match its original.
        image.AutoOrient();

        // Grayscale first: resizing one channel instead of three is the difference between 65 and 25 ms per photo.
        image.Grayscale();
        image.Resize(new MagickGeometry(AnalysisSize, AnalysisSize) { Greater = true });

        using var pixels = image.GetPixels();
        var luminance = pixels.ToByteArray("R")
            ?? throw new InvalidOperationException($"Could not read pixels of {imagePath}");
        var (width, height) = ((int)image.Width, (int)image.Height);

        return new ImageAnalysis(
            PerceptualHasher.ComputeHash(luminance, width, height),
            SharpnessMeter.Measure(luminance, width, height));
    }
}
