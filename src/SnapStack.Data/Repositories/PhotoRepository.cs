using Microsoft.EntityFrameworkCore;
using SnapStack.Core.Models;

namespace SnapStack.Data.Repositories;

public class PhotoRepository : IPhotoRepository
{
    private const int WriteBatchSize = 500;

    private readonly SnapStackDbContext _db;

    public PhotoRepository(SnapStackDbContext db) => _db = db;

    public Task AddRangeAsync(IEnumerable<PhotoRecord> photos, CancellationToken ct = default)
        => SaveInBatchesAsync(photos, (set, batch) => set.AddRange(batch), ct);

    public Task UpdateRangeAsync(IEnumerable<PhotoRecord> photos, CancellationToken ct = default)
        => SaveInBatchesAsync(photos, (set, batch) => set.UpdateRange(batch), ct);

    public async Task<List<PhotoRecord>> GetByStatusAsync(PhotoStatus status, CancellationToken ct = default)
        => await _db.Photos.AsNoTracking().Where(p => p.Status == status).ToListAsync(ct);

    public async Task<List<PhotoRecord>> GetByStatusesAsync(IReadOnlyCollection<PhotoStatus> statuses, CancellationToken ct = default)
        => await _db.Photos.AsNoTracking().Where(p => statuses.Contains(p.Status)).ToListAsync(ct);

    public async Task<HashSet<string>> GetOriginalPathsAsync(CancellationToken ct = default)
    {
        var paths = await _db.Photos.Select(p => p.OriginalPath).ToListAsync(ct);
        return new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<HashSet<string>> GetOutputPathsAsync(CancellationToken ct = default)
    {
        var paths = await _db.Photos
            .Where(p => p.OutputPath != null)
            .Select(p => p.OutputPath!)
            .ToListAsync(ct);
        return new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<PhotoSummary> GetSummaryAsync(CancellationToken ct = default)
    {
        var byStatus = await _db.Photos
            .GroupBy(p => p.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);

        var byOutcome = await _db.Photos
            .Where(p => p.ExportOutcome != ExportOutcome.None)
            .GroupBy(p => p.ExportOutcome)
            .Select(g => new { Outcome = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Outcome, x => x.Count, ct);

        var withErrors = await _db.Photos.CountAsync(p => p.LastError != null, ct);
        var groups = await _db.Photos
            .Where(p => p.DuplicateGroupId != null)
            .Select(p => p.DuplicateGroupId)
            .Distinct()
            .CountAsync(ct);
        var exact = await _db.Photos.CountAsync(p => p.DuplicateKind == DuplicateKind.Exact, ct);
        var similar = await _db.Photos.CountAsync(p => p.DuplicateKind == DuplicateKind.Similar, ct);

        return new PhotoSummary(byStatus, byOutcome, withErrors, groups, exact, similar);
    }

    // The tracker is cleared around every batch: EF scans all tracked entities on each SaveChanges,
    // so letting it grow makes large imports quadratic.
    private async Task SaveInBatchesAsync(
        IEnumerable<PhotoRecord> photos,
        Action<DbSet<PhotoRecord>, PhotoRecord[]> stage,
        CancellationToken ct)
    {
        foreach (var batch in photos.Chunk(WriteBatchSize))
        {
            _db.ChangeTracker.Clear();
            stage(_db.Photos, batch);
            await _db.SaveChangesAsync(ct);
            _db.ChangeTracker.Clear();
        }
    }
}
