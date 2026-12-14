using SnapStack.Core.Models;

namespace SnapStack.Deduplicate.Detection;

public static class DuplicateResolver
{
    /// <summary>
    /// Assigns a new group id and picks the preferred photo: one that export will not reject as blurry, then the
    /// highest resolution, then the most faces with open eyes net of those with closed ones (nobody blinking, nobody
    /// turned away), then the sharpest, then the largest file, then the earliest file name (path as a final
    /// deterministic tiebreak).
    /// Of the others, byte-identical copies of a better-ranked photo are <see cref="DuplicateKind.Exact"/>;
    /// the rest are different files of the same picture and are <see cref="DuplicateKind.Similar"/>.
    /// </summary>
    /// <param name="minSharpness">Export's blur cutoff. A keeper below it would leave the whole group out of the album
    /// while a sharp shot of the same moment sits in _rejected/similar.</param>
    public static Guid Resolve(IReadOnlyList<PhotoRecord> group, double minSharpness = 0)
    {
        var groupId = Guid.NewGuid();

        var ranked = group
            .OrderBy(p => p.Sharpness < minSharpness)
            .ThenByDescending(p => (long)(p.Width ?? 0) * (p.Height ?? 0))
            .ThenByDescending(p => (p.FacesEyesOpen ?? 0) - (p.FacesEyesClosed ?? 0))
            .ThenByDescending(p => p.Sharpness ?? 0)
            .ThenByDescending(p => p.FileSize)
            .ThenBy(p => p.FileName, StringComparer.Ordinal)
            .ThenBy(p => p.OriginalPath, StringComparer.Ordinal)
            .ToList();

        var seenFiles = new HashSet<string>();
        foreach (var photo in ranked)
        {
            var isCopy = !seenFiles.Add(photo.FileHash);

            photo.DuplicateGroupId = groupId;
            photo.IsPreferred = photo == ranked[0];
            photo.DuplicateKind = photo.IsPreferred ? DuplicateKind.None
                : isCopy ? DuplicateKind.Exact
                : DuplicateKind.Similar;
        }

        return groupId;
    }
}
