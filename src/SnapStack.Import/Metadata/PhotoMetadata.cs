namespace SnapStack.Import.Metadata;

public record PhotoMetadata
{
    public DateTime? DateTaken { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public string? Description { get; init; }
}
