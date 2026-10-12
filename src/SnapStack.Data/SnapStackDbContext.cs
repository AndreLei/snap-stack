using Microsoft.EntityFrameworkCore;
using SnapStack.Core.Models;

namespace SnapStack.Data;

public class SnapStackDbContext : DbContext
{
    public DbSet<PhotoRecord> Photos => Set<PhotoRecord>();

    public SnapStackDbContext(DbContextOptions<SnapStackDbContext> options) : base(options) { }

    /// <summary>Creates the schema if missing and switches SQLite to WAL for faster bulk writes.</summary>
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await Database.EnsureCreatedAsync(ct);
        await Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", ct);
        await Database.ExecuteSqlRawAsync("PRAGMA synchronous=NORMAL;", ct);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PhotoRecord>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.HasIndex(p => p.FileHash);
            entity.HasIndex(p => p.OriginalPath).IsUnique();
            entity.HasIndex(p => p.Status);
            entity.HasIndex(p => p.DuplicateGroupId);
            entity.HasIndex(p => new { p.DuplicateGroupId, p.IsPreferred });
            entity.HasIndex(p => new { p.Status, p.DateTaken });
            entity.Property(p => p.Status).HasConversion<string>();
            entity.Property(p => p.EnhancementStatus).HasConversion<string>();
            entity.Property(p => p.DuplicateKind).HasConversion<string>();
        });
    }
}
