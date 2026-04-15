using Microsoft.EntityFrameworkCore;
using SnapStack.Core.Models;

namespace SnapStack.Data;

public class SnapStackDbContext : DbContext
{
    public DbSet<PhotoRecord> Photos => Set<PhotoRecord>();

    public SnapStackDbContext(DbContextOptions<SnapStackDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PhotoRecord>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.HasIndex(p => p.FileHash).IsUnique();
            entity.HasIndex(p => p.OriginalPath);
            entity.HasIndex(p => p.Status);
            entity.HasIndex(p => p.DuplicateGroupId);
            entity.HasIndex(p => new { p.DuplicateGroupId, p.IsPreferred });
            entity.HasIndex(p => new { p.Status, p.DateTaken });
            entity.Property(p => p.Status).HasConversion<string>();
            entity.Property(p => p.EnhancementStatus).HasConversion<string>();
        });
    }
}
