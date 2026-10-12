namespace SnapStack.Core.Configuration;

public class SnapStackOptions
{
    public required string DatabasePath { get; set; }
    public string? InputPath { get; set; }
    public string? OutputPath { get; set; }
    public int MaxParallelism { get; set; } = Environment.ProcessorCount;

    /// <summary>Max Hamming distance (0-64) between perceptual hashes for two photos to count as similar.</summary>
    public int SimilarityThreshold { get; set; } = 10;

    public bool Verbose { get; set; }
}
