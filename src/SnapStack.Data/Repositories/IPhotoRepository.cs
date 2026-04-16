using SnapStack.Core.Models;

namespace SnapStack.Data.Repositories;

public interface IPhotoRepository
{
    Task AddAsync(PhotoRecord photo, CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<PhotoRecord> photos, CancellationToken ct = default);
    Task<PhotoRecord?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<bool> ExistsByHashAsync(string fileHash, CancellationToken ct = default);
    Task<List<PhotoRecord>> GetByStatusAsync(PhotoStatus status, CancellationToken ct = default);
    Task UpdateAsync(PhotoRecord photo, CancellationToken ct = default);
    Task UpdateRangeAsync(IEnumerable<PhotoRecord> photos, CancellationToken ct = default);
    Task<Dictionary<PhotoStatus, int>> GetCountByStatusAsync(CancellationToken ct = default);
}
