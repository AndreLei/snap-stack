namespace SnapStack.Core.Configuration;

public class SnapStackOptions
{
    public required string DatabasePath { get; set; }
    public string? InputPath { get; set; }
    public string? OutputPath { get; set; }
    public int MaxParallelism { get; set; } = Environment.ProcessorCount;
    public bool Verbose { get; set; }
}
