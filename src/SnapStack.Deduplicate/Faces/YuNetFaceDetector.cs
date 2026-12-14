using System.Numerics;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace SnapStack.Deduplicate.Faces;

/// <param name="LeftEye">The eye further left in the image (the person's right eye when they face the camera).</param>
internal readonly record struct DetectedFace(float Left, float Top, float Width, float Height, float Confidence, Vector2 LeftEye, Vector2 RightEye);

/// <summary>
/// Runs YuNet (OpenCV Zoo, MIT). Decoding follows OpenCV's FaceDetectorYN (modules/objdetect/src/face_detect.cpp):
/// three strides, one anchor per cell, score = sqrt(class x objectness), box centre and landmarks as offsets from
/// the cell in stride units, box size as exp() of the prediction.
/// </summary>
internal sealed class YuNetFaceDetector : IDisposable
{
    // Below OpenCV's demo default of 0.9, which missed faces in 28% of 400 real library photos that had them;
    // at 0.6 the face count matches the larger SCRFD model's.
    private const float ConfidenceThreshold = 0.6f;
    private const float OverlapThreshold = 0.3f;
    private static readonly int[] Strides = [8, 16, 32];

    private readonly InferenceSession _session;
    private readonly string _inputName;

    public YuNetFaceDetector(string modelPath, SessionOptions options)
    {
        _session = new InferenceSession(modelPath, options);
        _inputName = _session.InputMetadata.Keys.First();

        var missing = Strides.SelectMany(s => new[] { $"cls_{s}", $"obj_{s}", $"bbox_{s}", $"kps_{s}" })
            .Where(name => !_session.OutputMetadata.ContainsKey(name))
            .ToList();
        if (missing.Count > 0)
            throw new NotSupportedException($"{modelPath} is not a YuNet model: outputs {string.Join(", ", missing)} are missing");
    }

    /// <summary>Finds faces; coordinates are in the pixel space of <paramref name="image"/>.</summary>
    public IReadOnlyList<DetectedFace> Detect(RgbImage image)
    {
        // The model takes any size divisible by its largest stride; the padding stays black.
        var width = (image.Width + 31) / 32 * 32;
        var height = (image.Height + 31) / 32 * 32;

        using var outputs = _session.Run([NamedOnnxValue.CreateFromTensor(_inputName, CreateInput(image, width, height))]);
        var tensors = outputs.ToDictionary(o => o.Name, o => o.AsTensor<float>().ToArray());

        var faces = new List<DetectedFace>();
        foreach (var stride in Strides)
        {
            Decode(tensors[$"cls_{stride}"], tensors[$"obj_{stride}"], tensors[$"bbox_{stride}"], tensors[$"kps_{stride}"],
                stride, width / stride, faces);
        }

        return SuppressOverlaps(faces);
    }

    // OpenCV feeds YuNet blobFromImage(bgr) without scaling: BGR planes with raw 0-255 values.
    private static DenseTensor<float> CreateInput(RgbImage image, int width, int height)
    {
        var tensor = new DenseTensor<float>([1, 3, height, width]);
        var plane = width * height;
        var span = tensor.Buffer.Span;
        for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width; x++)
                for (var c = 0; c < 3; c++)
                    span[(2 - c) * plane + y * width + x] = image[x, y, c];

        return tensor;
    }

    private static void Decode(float[] cls, float[] obj, float[] boxes, float[] keypoints, int stride, int cols, List<DetectedFace> faces)
    {
        for (var cell = 0; cell < cls.Length; cell++)
        {
            var score = MathF.Sqrt(Math.Clamp(cls[cell], 0, 1) * Math.Clamp(obj[cell], 0, 1));
            if (score < ConfidenceThreshold)
                continue;

            var (row, col) = Math.DivRem(cell, cols);
            var b = cell * 4;
            var cx = (col + boxes[b]) * stride;
            var cy = (row + boxes[b + 1]) * stride;
            var w = MathF.Exp(boxes[b + 2]) * stride;
            var h = MathF.Exp(boxes[b + 3]) * stride;

            // Keypoints: the two eyes, nose tip, two mouth corners.
            var k = cell * 10;
            var eyeA = new Vector2((keypoints[k] + col) * stride, (keypoints[k + 1] + row) * stride);
            var eyeB = new Vector2((keypoints[k + 2] + col) * stride, (keypoints[k + 3] + row) * stride);
            var (left, right) = eyeA.X <= eyeB.X ? (eyeA, eyeB) : (eyeB, eyeA);

            faces.Add(new DetectedFace(cx - w / 2, cy - h / 2, w, h, score, left, right));
        }
    }

    private static List<DetectedFace> SuppressOverlaps(List<DetectedFace> faces)
    {
        var kept = new List<DetectedFace>();
        foreach (var face in faces.OrderByDescending(f => f.Confidence))
        {
            if (kept.All(k => Overlap(k, face) <= OverlapThreshold))
                kept.Add(face);
        }
        return kept;
    }

    private static float Overlap(DetectedFace a, DetectedFace b)
    {
        var w = Math.Min(a.Left + a.Width, b.Left + b.Width) - Math.Max(a.Left, b.Left);
        var h = Math.Min(a.Top + a.Height, b.Top + b.Height) - Math.Max(a.Top, b.Top);
        if (w <= 0 || h <= 0)
            return 0;
        var intersection = w * h;
        return intersection / (a.Width * a.Height + b.Width * b.Height - intersection);
    }

    public void Dispose() => _session.Dispose();
}
