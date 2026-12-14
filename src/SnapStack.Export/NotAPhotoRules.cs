using SnapStack.Core.Models;

namespace SnapStack.Export;

/// <summary>
/// Recognizes images that are not camera photos by the names phones and apps give them. Names are the one signal
/// every Takeout file has; on the real library these rules matched only screenshots, memes and app collages,
/// while photos people sent through Messenger ("received_") are real moments and stay album candidates.
/// </summary>
public static class NotAPhotoRules
{
    private static readonly (string Pattern, bool IsPrefix, ExportOutcome Outcome)[] Rules =
    [
        ("Screenshot", true, ExportOutcome.Screenshot),
        ("FunPic_", true, ExportOutcome.Collage),
        ("inCollage_", true, ExportOutcome.Collage),
        ("-COLLAGE", false, ExportOutcome.Collage),
        ("FB_IMG_", true, ExportOutcome.SavedFromSocial),
        ("Messenger_creation_", true, ExportOutcome.SavedFromSocial),
    ];

    public static ExportOutcome? Classify(string fileName)
    {
        foreach (var (pattern, isPrefix, outcome) in Rules)
        {
            var matches = isPrefix
                ? fileName.StartsWith(pattern, StringComparison.OrdinalIgnoreCase)
                : fileName.Contains(pattern, StringComparison.OrdinalIgnoreCase);
            if (matches)
                return outcome;
        }
        return null;
    }
}
