using Microsoft.EntityFrameworkCore;
using NovelForgeEngine.Desktop.Entities;

namespace NovelForgeEngine.Desktop.Data;

/// <summary>
/// Entity Framework Core SQLite database context storing NovelForge Desktop books, volumes,
/// chapters, dictionaries, and edition history.
/// </summary>
internal sealed class NovelForgeDbContext(DbContextOptions<NovelForgeDbContext> options) : DbContext(options)
{
    /// <summary>Gets the <c>Books</c> table.</summary>
    public DbSet<BookEntity> Books => Set<BookEntity>();

    /// <summary>Gets the <c>Volumes</c> table.</summary>
    public DbSet<VolumeEntity> Volumes => Set<VolumeEntity>();

    /// <summary>Gets the <c>Chapters</c> table.</summary>
    public DbSet<ChapterEntity> Chapters => Set<ChapterEntity>();

    /// <summary>Gets the <c>DictionaryEntries</c> table.</summary>
    public DbSet<DictionaryEntryEntity> DictionaryEntries => Set<DictionaryEntryEntity>();

    /// <summary>Gets the <c>HistoryEntries</c> table.</summary>
    public DbSet<HistoryEntryEntity> HistoryEntries => Set<HistoryEntryEntity>();

    /// <summary>Gets the <c>AppSettings</c> key-value configuration table.</summary>
    public DbSet<AppSettingEntity> AppSettings => Set<AppSettingEntity>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<BookEntity>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.HasIndex(b => b.UpdatedTimestamp);
        });

        modelBuilder.Entity<VolumeEntity>(entity =>
        {
            entity.HasKey(v => v.Id);
            entity.HasIndex(v => new { v.BookId, v.SortOrder });
            entity.HasOne(v => v.Book)
                .WithMany(b => b.Volumes)
                .HasForeignKey(v => v.BookId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ChapterEntity>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.HasIndex(c => new { c.BookId, c.SortOrder });
            entity.HasIndex(c => c.VolumeId);
            entity.HasOne(c => c.Book)
                .WithMany(b => b.Chapters)
                .HasForeignKey(c => c.BookId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(c => c.Volume)
                .WithMany()
                .HasForeignKey(c => c.VolumeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DictionaryEntryEntity>(entity =>
        {
            entity.HasKey(d => d.Id);
            entity.Property(d => d.Id).ValueGeneratedOnAdd();
            entity.HasIndex(d => new { d.BookId, d.SortOrder });
            entity.HasOne(d => d.Book)
                .WithMany(b => b.DictionaryEntries)
                .HasForeignKey(d => d.BookId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<HistoryEntryEntity>(entity =>
        {
            entity.HasKey(h => h.Id);
            entity.HasIndex(h => h.CreatedTimestamp);
            entity.HasOne(h => h.Book)
                .WithMany(b => b.HistoryEntries)
                .HasForeignKey(h => h.BookId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<AppSettingEntity>(entity =>
        {
            entity.HasKey(s => s.Key);
        });
    }
}
