using System.Numerics;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace SnapStack.Deduplicate.Faces;

/// <summary>Runs OpenVINO's open-closed-eye-0001: a 32x32 BGR eye patch in, (closed, open) scores out.</summary>
internal sealed class EyeStateClassifier : IDisposable
{
    private const int PatchSize = 32;

    private readonly InferenceSession _session;
    private readonly string _inputName;

    public EyeStateClassifier(string modelPath, SessionOptions options)
    {
        _session = new InferenceSession(modelPath, options);
        _inputName = _session.InputMetadata.Keys.First();
    }

    /// <param name="center">Eye centre in <paramref name="image"/> pixels.</param>
    /// <param name="size">Edge length of the square patch around the eye.</param>
    /// <param name="angle">Head tilt in radians; the patch is sampled level with the line between the eyes.</param>
    /// <returns>Probability (0-1) that the eye is open.</returns>
    public float OpenProbability(RgbImage image, Vector2 center, float size, float angle)
    {
        using var outputs = _session.Run([NamedOnnxValue.CreateFromTensor(_inputName, SamplePatch(image, center, size, angle))]);
        var scores = outputs[0].AsTensor<float>().ToArray();

        // The model ends in a softmax already; normalizing again keeps this right if an export leaves it out.
        var (closed, open) = (scores[0], scores[1]);
        if (closed < 0 || open < 0 || Math.Abs(closed + open - 1) > 0.01f)
            (closed, open) = (MathF.Exp(closed), MathF.Exp(open));
        return open / (closed + open);
    }

    // The model expects BGR planes as (value - 127) / 255 (Open Model Zoo: mean 127, scale 255).
    private static DenseTensor<float> SamplePatch(RgbImage image, Vector2 center, float size, float angle)
    {
        var tensor = new DenseTensor<float>([1, 3, PatchSize, PatchSize]);
        var (sin, cos) = MathF.SinCos(angle);
        var step = size / PatchSize;

        for (var v = 0; v < PatchSize; v++)
            for (var u = 0; u < PatchSize; u++)
            {
                var dx = (u + 0.5f) * step - size / 2;
                var dy = (v + 0.5f) * step - size / 2;
                var x = center.X + dx * cos - dy * sin;
                var y = center.Y + dx * sin + dy * cos;

                for (var c = 0; c < 3; c++)
                    tensor[0, 2 - c, v, u] = (Bilinear(image, x, y, c) - 127f) / 255f;
            }

        return tensor;
    }

    private static float Bilinear(RgbImage image, float x, float y, int channel)
    {
        x = Math.Clamp(x - 0.5f, 0, image.Width - 1);
        y = Math.Clamp(y - 0.5f, 0, image.Height - 1);
        var x0 = (int)x;
        var y0 = (int)y;
        var x1 = Math.Min(x0 + 1, image.Width - 1);
        var y1 = Math.Min(y0 + 1, image.Height - 1);
        var fx = x - x0;
        var fy = y - y0;

        var top = image[x0, y0, channel] * (1 - fx) + image[x1, y0, channel] * fx;
        var bottom = image[x0, y1, channel] * (1 - fx) + image[x1, y1, channel] * fx;
        return top * (1 - fy) + bottom * fy;
    }

    public void Dispose() => _session.Dispose();
}
