using SnapStack.Core.Models;

namespace SnapStack.Export;

public static class ExportPlanner
{
    public const string RejectedFolder = "_rejected";
    public const string HighlightsFolder = "_highlights";

    /// <summary>Unknown size or sharpness never rejects a photo: without evidence it stays an album candidate.</summary>
    public static ExportOutcome Decide(PhotoRecord photo, double minSharpness, int minLongEdge)
    {
        if (photo.DuplicateKind == DuplicateKind.Exact) return ExportOutcome.ExactCopy;
        if (photo.DuplicateKind == DuplicateKind.Similar) return ExportOutcome.Similar;
        if (NotAPhotoRules.Classify(photo.FileName) is { } notAPhoto) return notAPhoto;
        if (Math.Max(photo.Width ?? int.MaxValue, photo.Height ?? int.MaxValue) < minLongEdge) return ExportOutcome.TooSmall;
        if (photo.Sharpness < minSharpness) return ExportOutcome.Blurry;
        return ExportOutcome.Kept;
    }

    /// <summary>
    /// Path relative to the output root, or null when nothing is written for <paramref name="outcome"/>.
    /// Rejects mirror the album structure under <see cref="RejectedFolder"/>, so a wrongly rejected photo is
    /// easy to find and move back. Exact copies are byte-identical to a photo that is exported anyway.
    /// </summary>
    public static string? RelativePath(ExportOutcome outcome, string albumPath) => outcome switch
    {
        ExportOutcome.Kept => albumPath,
        ExportOutcome.Similar => Path.Combine(RejectedFolder, "similar", albumPath),
        ExportOutcome.Blurry => Path.Combine(RejectedFolder, "blurry", albumPath),
        ExportOutcome.TooSmall => Path.Combine(RejectedFolder, "small", albumPath),
        ExportOutcome.Screenshot => Path.Combine(RejectedFolder, "screenshots", albumPath),
        ExportOutcome.Collage => Path.Combine(RejectedFolder, "collages", albumPath),
        ExportOutcome.SavedFromSocial => Path.Combine(RejectedFolder, "social", albumPath),
        _ => null
    };
}
