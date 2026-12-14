using ImageMagick;

namespace SnapStack.Deduplicate.Faces;

/// <summary>Interleaved 8-bit RGB pixels, the layout both face models are fed from.</summary>
internal sealed record RgbImage(byte[] Pixels, int Width, int Height)
{
    public static RgbImage From(IMagickImage<byte> image)
    {
        // Grayscale and CMYK JPEGs exist in real libraries; the models need three sRGB channels.
        if (image.ColorSpace != ColorSpace.sRGB)
            image.ColorSpace = ColorSpace.sRGB;
        image.ColorType = ColorType.TrueColor;

        using var pixels = image.GetPixels();
        var rgb = pixels.ToByteArray(PixelMapping.RGB)
            ?? throw new InvalidOperationException("Could not read RGB pixels");
        return new RgbImage(rgb, (int)image.Width, (int)image.Height);
    }

    public byte this[int x, int y, int channel] => Pixels[(y * Width + x) * 3 + channel];
}
