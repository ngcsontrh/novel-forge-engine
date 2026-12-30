using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using Microsoft.EntityFrameworkCore;
using NovelForgeEngine.Desktop.Entities;
using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Data.Repositories;

/// <summary>
/// EF Core SQLite implementation of <see cref="IBookRepository"/>.
/// </summary>
internal sealed class SqliteBookRepository(INovelDbContextFactory contextFactory) : IBookRepository
{
    /// <inheritdoc />
    public Task<IReadOnlyList<BookProject>> LoadAllAsync(CancellationToken cancellationToken = default) =>
        Task.Run<IReadOnlyList<BookProject>>(async () =>
        {
            await using var db = await contextFactory.CreateContextAsync(cancellationToken).ConfigureAwait(false);
            var entities = await db.Books
                .AsNoTracking()
                .AsSplitQuery()
                .Include(b => b.Volumes)
                .Include(b => b.Chapters)
                .Include(b => b.DictionaryEntries)
                .OrderByDescending(b => b.UpdatedTimestamp)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            return entities.Select(MapToBookProject).ToList();
        }, cancellationToken);

    /// <inheritdoc />
    public Task SaveAsync(BookProject book, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(book);

        return Task.Run(async () =>
        {
            await using var db = await contextFactory.CreateContextAsync(cancellationToken).ConfigureAwait(false);
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            var existing = await db.Books
                .FirstOrDefaultAsync(b => b.Id == book.Id, cancellationToken)
                .ConfigureAwait(false);

            if (existing is null)
            {
                existing = new BookEntity { Id = book.Id };
                db.Books.Add(existing);
            }
            else
            {
                await db.Chapters.Where(c => c.BookId == book.Id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                await db.Volumes.Where(v => v.BookId == book.Id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                await db.DictionaryEntries.Where(d => d.BookId == book.Id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            }

            existing.Title = book.Title;
            existing.Author = book.Author;
            existing.Language = book.Language;
            existing.Tags = book.Tags;
            existing.Description = book.Description;
            existing.SourceFile = book.SourceFile;
            existing.UpdatedTimestamp = book.UpdatedTimestamp;
            existing.ActiveChapterId = book.ActiveChapterId;
            existing.CoverBytes = book.CoverBytes;
            existing.CoverWidth = book.CoverWidth;
            existing.CoverHeight = book.CoverHeight;
            existing.OriginalCoverBytes = book.OriginalCoverBytes;
            existing.OriginalCoverWidth = book.OriginalCoverWidth;
            existing.OriginalCoverHeight = book.OriginalCoverHeight;

            bool previousAutoDetect = db.ChangeTracker.AutoDetectChangesEnabled;
            db.ChangeTracker.AutoDetectChangesEnabled = false;
            try
            {
                var volumeEntities = new VolumeEntity[book.Volumes.Count];
                for (int i = 0; i < book.Volumes.Count; i++)
                {
                    var vol = book.Volumes[i];
                    volumeEntities[i] = new VolumeEntity
                    {
                        Id = vol.Id,
                        BookId = book.Id,
                        Name = vol.Name,
                        SortOrder = i,
                        IsExpanded = vol.IsExpanded,
                    };
                }

                var chapterEntities = new ChapterEntity[book.Chapters.Count];
                for (int i = 0; i < book.Chapters.Count; i++)
                {
                    var ch = book.Chapters[i];
                    chapterEntities[i] = new ChapterEntity
                    {
                        Id = ch.Id,
                        BookId = book.Id,
                        VolumeId = ch.VolumeId,
                        SortOrder = i,
                        IsSelected = ch.IsSelected,
                        Status = ch.Status,
                        OrigTitle = ch.OrigTitle,
                        OrigContent = ch.OrigContent,
                        TransTitle = ch.TransTitle,
                        TransContent = ch.TransContent,
                    };
                }

                var dictionaryEntities = new DictionaryEntryEntity[book.DictionaryEntries.Count];
                for (int i = 0; i < book.DictionaryEntries.Count; i++)
                {
                    var entry = book.DictionaryEntries[i];
                    dictionaryEntities[i] = new DictionaryEntryEntity
                    {
                        BookId = book.Id,
                        SortOrder = i,
                        Source = entry.Source,
                        Target = entry.Target,
                    };
                }

                db.Volumes.AddRange(volumeEntities);
                db.Chapters.AddRange(chapterEntities);
                db.DictionaryEntries.AddRange(dictionaryEntities);
            }
            finally
            {
                db.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task UpdateMetadataAsync(BookProject book, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(book);

        return Task.Run(async () =>
        {
            await using var db = await contextFactory.CreateContextAsync(cancellationToken).ConfigureAwait(false);
            var existing = await db.Books
                .FirstOrDefaultAsync(b => b.Id == book.Id, cancellationToken)
                .ConfigureAwait(false);
            if (existing is null)
                return;

            existing.Title = book.Title;
            existing.Author = book.Author;
            existing.Language = book.Language;
            existing.Tags = book.Tags;
            existing.Description = book.Description;
            existing.UpdatedTimestamp = book.UpdatedTimestamp;
            existing.ActiveChapterId = book.ActiveChapterId;
            existing.CoverBytes = book.CoverBytes;
            existing.CoverWidth = book.CoverWidth;
            existing.CoverHeight = book.CoverHeight;
            existing.OriginalCoverBytes = book.OriginalCoverBytes;
            existing.OriginalCoverWidth = book.OriginalCoverWidth;
            existing.OriginalCoverHeight = book.OriginalCoverHeight;

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task DeleteAsync(string bookId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bookId);

        return Task.Run(async () =>
        {
            await using var db = await contextFactory.CreateContextAsync(cancellationToken).ConfigureAwait(false);
            var entity = await db.Books
                .FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken)
                .ConfigureAwait(false);
            if (entity is null)
                return;

            db.Books.Remove(entity);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }, cancellationToken);
    }

    private static BookProject MapToBookProject(BookEntity entity)
    {
        var volumes = new ObservableCollection<VolumeItem>(
            entity.Volumes
                .OrderBy(v => v.SortOrder)
                .Select(v => new VolumeItem(v.Id, v.Name, v.IsExpanded)));

        var chapters = new ObservableCollection<ChapterItem>(
            entity.Chapters
                .OrderBy(c => c.SortOrder)
                .Select(c => new ChapterItem(
                    c.Id,
                    c.VolumeId,
                    c.IsSelected,
                    c.Status,
                    c.OrigTitle,
                    c.OrigContent,
                    c.TransTitle,
                    c.TransContent)));

        var dictionary = entity.DictionaryEntries
            .OrderBy(d => d.SortOrder)
            .Select(d => new DictionaryEntryItem(d.Source, d.Target));

        bool hasCover = entity.CoverBytes is { Length: > 0 };
        Bitmap? coverBitmap = hasCover ? TryDecodeBitmap(entity.CoverBytes) : null;

        return new BookProject(
            id: entity.Id,
            title: entity.Title,
            author: entity.Author,
            language: entity.Language,
            tags: entity.Tags,
            description: entity.Description,
            sourceFile: entity.SourceFile,
            updatedDisplay: SqliteNovelDbContextFactory.FormatTimestamp(entity.UpdatedTimestamp),
            updatedTimestamp: entity.UpdatedTimestamp,
            displayChapterCount: chapters.Count,
            hasCover: hasCover,
            coverBitmap: coverBitmap,
            volumes: volumes,
            chapters: chapters,
            activeChapterId: entity.ActiveChapterId,
            dictionaryEntries: dictionary,
            coverBytes: entity.CoverBytes,
            coverWidth: entity.CoverWidth,
            coverHeight: entity.CoverHeight,
            originalCoverBytes: entity.OriginalCoverBytes,
            originalCoverWidth: entity.OriginalCoverWidth,
            originalCoverHeight: entity.OriginalCoverHeight);
    }

    private static Bitmap? TryDecodeBitmap(byte[]? bytes)
    {
        if (bytes is not { Length: > 0 })
            return null;

        try
        {
            using var ms = new MemoryStream(bytes, writable: false);
            return new Bitmap(ms);
        }
        catch
        {
            // Headless unit tests without Avalonia Skia platform still retain CoverBytes and HasCover.
            return null;
        }
    }
}
