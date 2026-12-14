namespace SnapStack.Core.Models;

/// <summary>What Export did with a photo. "Copied" means copied or, with --link, hard-linked.</summary>
public enum ExportOutcome
{
    /// <summary>Not exported yet.</summary>
    None      = 0,

    /// <summary>Copied into its album folder: a candidate for the printed album.</summary>
    Kept      = 1,

    /// <summary>Byte-identical copy of a better-ranked photo in its group; not copied at all.</summary>
    ExactCopy = 2,

    /// <summary>Near-duplicate that lost to a better shot; copied to the rejected folder for review.</summary>
    Similar   = 3,

    /// <summary>Below the sharpness threshold; copied to the rejected folder for review.</summary>
    Blurry    = 4,

    /// <summary>Too few pixels for a decent print; copied to the rejected folder for review.</summary>
    TooSmall  = 5,

    /// <summary>A phone screenshot; copied to the rejected folder for review.</summary>
    Screenshot = 6,

    /// <summary>A collage made by an app from photos that are in the library themselves; copied to the rejected folder.</summary>
    Collage = 7,

    /// <summary>An image saved from social media (memes, shared posts); copied to the rejected folder for review.</summary>
    SavedFromSocial = 8,
}
