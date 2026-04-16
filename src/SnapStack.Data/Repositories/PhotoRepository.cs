using Microsoft.EntityFrameworkCore;
using SnapStack.Core.Models;

namespace SnapStack.Data.Repositories;

public class PhotoRepository : IPhotoRepository
{
    private readonly SnapStackDbContext _db;

    public PhotoRepository(SnapStackDbContext db) => _db = db;

    public async Task AddAsync(PhotoRecord photo, CancellationToken ct = default)
    {
        _db.Photos.Add(photo);
        await _db.SaveChangesAsync(ct);
    }

    public async Task AddRangeAsync(IEnumerable<PhotoRecord> photos, CancellationToken ct = default)
    {
        _db.Photos.AddRange(photos);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<PhotoRecord?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _db.Photos.FindAsync([id], ct);

    public async Task<bool> ExistsByHashAsync(string fileHash, CancellationToken ct = default)
        => await _db.Photos.AnyAsync(p => p.FileHash == fileHash, ct);

    public async Task<List<PhotoRecord>> GetByStatusAsync(PhotoStatus status, CancellationToken ct = default)
        => await _db.Photos.Where(p => p.Status == status).ToListAsync(ct);

    public async Task UpdateAsync(PhotoRecord photo, CancellationToken ct = default)
    {
        _db.Photos.Update(photo);
        await _db.SaveChangesAsync(ct);
    }

    public async Task UpdateRangeAsync(IEnumerable<PhotoRecord> photos, CancellationToken ct = default)
    {
        _db.Photos.UpdateRange(photos);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<Dictionary<PhotoStatus, int>> GetCountByStatusAsync(CancellationToken ct = default)
        => await _db.Photos
            .GroupBy(p => p.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);
}
