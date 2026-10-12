namespace SnapStack.Core.Models;

/// <summary>How a non-preferred photo relates to the preferred photo of its duplicate group.</summary>
public enum DuplicateKind
{
    /// <summary>Not a duplicate, or the preferred photo of its group.</summary>
    None    = 0,

    /// <summary>Byte-identical copy of another photo; safe to drop.</summary>
    Exact   = 1,

    /// <summary>Visually similar (re-save, burst shot); a different photo that needs a human decision.</summary>
    Similar = 2,
}
