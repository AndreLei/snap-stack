namespace SnapStack.Core.Models;

public class PhotoRecord
{
    public Guid Id { get; set; }
    public required string OriginalPath { get; set; }
    public required string FileName { get; set; }

    /// <summary>Local wall-clock capture time; drives album dates.</summary>
    public DateTime? DateTaken { get; set; }

    /// <summary>Capture time in UTC (best effort); drives duplicate time windows so sources with and without timezone info compare correctly.</summary>
    public DateTime? DateTakenUtc { get; set; }

    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? Country { get; set; }
    public string? City { get; set; }
    public required string FileHash { get; set; }
    public long FileSize { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public long? PerceptualHash { get; set; }
    public Guid? DuplicateGroupId { get; set; }
    public DuplicateKind DuplicateKind { get; set; } = DuplicateKind.None;
    public bool IsPreferred { get; set; } = true;
    public EnhancementStatus EnhancementStatus { get; set; } = EnhancementStatus.None;
    public string? OutputPath { get; set; }
    public PhotoStatus Status { get; set; } = PhotoStatus.Imported;

    /// <summary>Last non-fatal processing problem for this photo (e.g. undecodable image), surfaced by the status command.</summary>
    public string? LastError { get; set; }

    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
}
