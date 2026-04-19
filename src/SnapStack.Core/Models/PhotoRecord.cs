namespace SnapStack.Core.Models;

public class PhotoRecord
{
    public Guid Id { get; set; }
    public required string OriginalPath { get; set; }
    public required string FileName { get; set; }
    public DateTime? DateTaken { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? Country { get; set; }
    public string? City { get; set; }
    public required string FileHash { get; set; }
    public long FileSize { get; set; }
    public string? PerceptualHash { get; set; }
    public Guid? DuplicateGroupId { get; set; }
    public bool IsPreferred { get; set; } = true;
    public EnhancementStatus EnhancementStatus { get; set; } = EnhancementStatus.None;
    public string? OutputPath { get; set; }
    public PhotoStatus Status { get; set; } = PhotoStatus.Imported;
    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
}
