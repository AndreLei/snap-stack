namespace SnapStack.Core.Configuration;

public class SnapStackOptions
{
    public required string DatabasePath { get; set; }
    public string? InputPath { get; set; }
    public string? OutputPath { get; set; }
    public int MaxParallelism { get; set; } = Environment.ProcessorCount;

    /// <summary>Max Hamming distance (0-64) between perceptual hashes for two photos to count as similar.</summary>
    public int SimilarityThreshold { get; set; } = 10;

    /// <summary>Photos scoring below this sharpness are exported as blurry rejects instead of album candidates.</summary>
    public double MinSharpness { get; set; } = DefaultMinSharpness;

    // Deliberately low. On 42,307 real phone photos, 10 of 11 sampled photos scoring under 8 were junk (black or
    // blank frames, heavy smear); of 13 scoring 8-15, most were soft but wanted photos of people.
    public const double DefaultMinSharpness = 8;

    /// <summary>Photos whose longer side has fewer pixels are exported as too-small rejects (0 disables the check).</summary>
    public int MinLongEdge { get; set; } = DefaultMinLongEdge;

    // 900 px still makes a decent 9x13 cm print. A higher limit rejected 960x720 keepsakes (scan stills, pictures
    // received from others); what falls below 900 on real data is social-media previews and stickers.
    public const int DefaultMinLongEdge = 900;

    /// <summary>Export creates hard links instead of copies: no extra disk space, but output and source share their content.</summary>
    public bool LinkInsteadOfCopy { get; set; }

    /// <summary>
    /// Export drops a file with this name into its output folder. Import skips every folder that contains one,
    /// so an output folder placed inside the photo library is never imported as if it were more photos.
    /// </summary>
    public const string OutputMarkerFileName = ".snapstack-output";

    public bool Verbose { get; set; }
}
