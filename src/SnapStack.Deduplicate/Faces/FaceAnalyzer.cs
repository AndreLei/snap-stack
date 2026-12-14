using System.Numerics;
using ImageMagick;
using Microsoft.ML.OnnxRuntime;

namespace SnapStack.Deduplicate.Faces;

/// <summary>Main faces of a photo with both eyes clearly open, and with both clearly closed.</summary>
public readonly record struct FaceAnalysis(int FacesEyesOpen, int FacesEyesClosed)
{
    // Only a clear verdict on both eyes counts. Glances down, squints and turned heads land in between, and letting
    // them decide made near-identical shots trade places on noise; those cases fall through to sharpness.
    private const float ClearlyOpen = 0.9f;
    private const float ClearlyClosed = 0.1f;

    public static FaceAnalysis From(IReadOnlyCollection<FaceEyes> faces) => new(
        faces.Count(f => Math.Min(f.LeftOpen, f.RightOpen) >= ClearlyOpen),
        faces.Count(f => Math.Max(f.LeftOpen, f.RightOpen) <= ClearlyClosed));
}

/// <summary>Probability that each eye of one face is open.</summary>
public readonly record struct FaceEyes(float LeftOpen, float RightOpen);

/// <summary>
/// Counts faces with open and with closed eyes so the best shot of a burst can be the one where nobody blinks.
/// Thread-safe: one instance serves all parallel workers.
/// </summary>
public sealed class FaceAnalyzer : IDisposable
{
    // Eyes need more pixels than duplicate detection does: at 1600px an eye in a group photo is still ~20px across.
    private const uint DecodeSize = 1600;

    // Measured on 400 real photos: at 960px YuNet places the eyes precisely enough that 61% of faces get a clear
    // open/closed verdict, against 58% at 640px; detection time is a small part of the per-photo cost.
    private const uint DetectionSize = 960;

    // Faces much smaller than the largest one are bystanders; their blinks don't make the shot worse.
    private const float MinFaceWidthRelativeToLargest = 0.5f;

    // Below this an eye patch is too few pixels for the classifier to tell anything.
    private const float MinEyePatchSize = 16;

    private readonly YuNetFaceDetector _detector;
    private readonly EyeStateClassifier _eyes;

    public FaceAnalyzer()
    {
        // Photos are analyzed in parallel by the caller; extra threads inside each call only compete.
        ResourceLimits.Thread = 1;
        using var options = new SessionOptions { IntraOpNumThreads = 1, InterOpNumThreads = 1 };

        var modelFolder = Path.Combine(AppContext.BaseDirectory, "onnx");
        _detector = new YuNetFaceDetector(RequireModel(modelFolder, "face_detection_yunet_2026may.onnx"), options);
        _eyes = new EyeStateClassifier(RequireModel(modelFolder, "open_closed_eye.onnx"), options);
    }

    private static string RequireModel(string folder, string fileName)
    {
        var path = Path.Combine(folder, fileName);
        return File.Exists(path)
            ? path
            : throw new FileNotFoundException($"Face model missing: {path}. The models are copied to the build output; rebuild the solution.", path);
    }

    public FaceAnalysis Analyze(string imagePath) => FaceAnalysis.From(MeasureEyes(imagePath));

    /// <summary>Eye-open probabilities of the main faces; faces too small to judge are left out.</summary>
    public IReadOnlyList<FaceEyes> MeasureEyes(string imagePath)
    {
        var settings = new MagickReadSettings();
        settings.SetDefine(MagickFormat.Jpeg, "size", $"{DecodeSize}x{DecodeSize}");

        using var image = new MagickImage(imagePath, settings);
        image.AutoOrient();
        image.Resize(new MagickGeometry(DecodeSize, DecodeSize) { Greater = true });
        var full = RgbImage.From(image);

        using var small = image.Clone();
        small.Resize(new MagickGeometry(DetectionSize, DetectionSize) { Greater = true });
        var detection = RgbImage.From(small);

        var faces = _detector.Detect(detection);
        if (faces.Count == 0)
            return [];

        var scale = (float)full.Width / detection.Width;
        var largest = faces.Max(f => f.Width);
        var measured = new List<FaceEyes>();

        foreach (var face in faces.Where(f => f.Width >= largest * MinFaceWidthRelativeToLargest))
        {
            var left = face.LeftEye * scale;
            var right = face.RightEye * scale;

            // Patch edge of 2/3 of the eye distance frames the eye with its lids, as FaceAiSharp does.
            var patch = Vector2.Distance(left, right) * 2 / 3;
            if (patch < MinEyePatchSize)
                continue;

            var angle = MathF.Atan2(right.Y - left.Y, right.X - left.X);
            measured.Add(new FaceEyes(
                _eyes.OpenProbability(full, left, patch, angle),
                _eyes.OpenProbability(full, right, patch, angle)));
        }

        return measured;
    }

    public void Dispose()
    {
        _detector.Dispose();
        _eyes.Dispose();
    }
}
