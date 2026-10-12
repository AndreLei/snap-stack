namespace SnapStack.Import.Metadata;

public record PhotoMetadata
{
    /// <summary>Local wall-clock capture time (e.g. EXIF DateTimeOriginal).</summary>
    public DateTime? DateTaken { get; init; }

    /// <summary>Capture time in UTC (e.g. Takeout photoTakenTime, or EXIF with an offset tag).</summary>
    public DateTime? DateTakenUtc { get; init; }

    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public int? Width { get; init; }
    public int? Height { get; init; }
    public string? Description { get; init; }

    public bool HasLocation => Latitude.HasValue && Longitude.HasValue;

    /// <summary>
    /// Fills fields missing here from <paramref name="fallback"/>. Coordinates and dimensions are taken
    /// as pairs so latitude from one source is never combined with longitude from another.
    /// </summary>
    public PhotoMetadata MergeWith(PhotoMetadata fallback)
    {
        var location = HasLocation ? this : fallback;
        var dimensions = Width.HasValue && Height.HasValue ? this : fallback;

        return new PhotoMetadata
        {
            DateTaken = DateTaken ?? fallback.DateTaken,
            DateTakenUtc = DateTakenUtc ?? fallback.DateTakenUtc,
            Latitude = location.Latitude,
            Longitude = location.Longitude,
            Width = dimensions.Width,
            Height = dimensions.Height,
            Description = Description ?? fallback.Description
        };
    }
}
