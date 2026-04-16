using SnapStack.Core.Models;

namespace SnapStack.Organize.Grouping;

public interface IGroupingStrategy
{
    string GetAlbumPath(PhotoRecord photo);
}
