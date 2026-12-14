namespace SnapStack.Core.Models;

public class PhotoRecord
{
    public Guid Id { get; set; }
    public required string OriginalPath { get; set; }
    public required string FileName { get; set; }

    /// <summary>Local wall-clock capture time; drives album dates and burst detection.</summary>
    public DateTime? DateTaken { get; set; }

    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? Country { get; set; }
    public string? City { get; set; }
    public required string FileHash { get; set; }
    public long FileSize { get; set; }
    /// <summary>How often the photo was opened in Google Photos; null without a Takeout sidecar.</summary>
    public int? Views { get; set; }

    public int? Width { get; set; }
    public int? Height { get; set; }
    public long? PerceptualHash { get; set; }

    /// <summary>Sharpness score (higher is sharper); null until measured or when the image could not be decoded.</summary>
    public double? Sharpness { get; set; }

    /// <summary>
    /// Main faces with both eyes judged open / both closed; both 0 for a photo without faces. Null until analyzed, which happens
    /// only for photos in a group of different shots, where they decide which shot is kept.
    /// </summary>
    public int? FacesEyesOpen { get; set; }
    public int? FacesEyesClosed { get; set; }

    public Guid? DuplicateGroupId { get; set; }
    public DuplicateKind DuplicateKind { get; set; } = DuplicateKind.None;
    public bool IsPreferred { get; set; } = true;
    public string? OutputPath { get; set; }
    public PhotoStatus Status { get; set; } = PhotoStatus.Imported;
    public ExportOutcome ExportOutcome { get; set; } = ExportOutcome.None;

    /// <summary>Last non-fatal processing problem for this photo (e.g. undecodable image), surfaced by the status command.</summary>
    public string? LastError { get; set; }

    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
}
