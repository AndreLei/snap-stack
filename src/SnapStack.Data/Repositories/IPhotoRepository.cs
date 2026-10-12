using SnapStack.Core.Models;

namespace SnapStack.Data.Repositories;

/// <summary>
/// Photos returned by this repository are detached (not change-tracked); persist modifications with
/// <see cref="UpdateRangeAsync"/>. This keeps memory and save cost flat regardless of library size.
/// </summary>
public interface IPhotoRepository
{
    Task AddRangeAsync(IEnumerable<PhotoRecord> photos, CancellationToken ct = default);
    Task<List<PhotoRecord>> GetByStatusAsync(PhotoStatus status, CancellationToken ct = default);
    Task<List<PhotoRecord>> GetByStatusesAsync(IReadOnlyCollection<PhotoStatus> statuses, CancellationToken ct = default);
    Task<HashSet<string>> GetOriginalPathsAsync(CancellationToken ct = default);
    Task<HashSet<string>> GetOutputPathsAsync(CancellationToken ct = default);
    Task UpdateRangeAsync(IEnumerable<PhotoRecord> photos, CancellationToken ct = default);
    Task<PhotoSummary> GetSummaryAsync(CancellationToken ct = default);
}
