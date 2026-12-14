using SnapStack.Core.Models;

namespace SnapStack.Organize.Grouping;

public interface IGroupingStrategy
{
    /// <summary>
    /// Returns the album folder (relative path) for each photo, in the same order. The strategy sees the whole
    /// batch so that an album can be named after what it contains.
    /// </summary>
    IReadOnlyList<string> GetAlbumPaths(IReadOnlyList<PhotoRecord> photos);
}
