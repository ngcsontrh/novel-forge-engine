using Microsoft.EntityFrameworkCore;
using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Data.Repositories;

/// <summary>
/// EF Core SQLite implementation of <see cref="IChapterRepository"/>.
/// </summary>
internal sealed class SqliteChapterRepository(INovelDbContextFactory contextFactory) : IChapterRepository
{
    /// <inheritdoc />
    public Task SaveAsync(
        string bookId,
        ChapterItem chapter,
        long updatedTimestamp,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bookId);
        ArgumentNullException.ThrowIfNull(chapter);

        return Task.Run(async () =>
        {
            await using var db = await contextFactory.CreateContextAsync(cancellationToken).ConfigureAwait(false);
            var entity = await db.Chapters.FirstOrDefaultAsync(
                c => c.Id == chapter.Id && c.BookId == bookId,
                cancellationToken).ConfigureAwait(false);

            if (entity is null)
                return;

            entity.IsSelected = chapter.IsSelected;
            entity.Status = chapter.Status;
            entity.OrigTitle = chapter.OrigTitle;
            entity.OrigContent = chapter.OrigContent;
            entity.TransTitle = chapter.TransTitle;
            entity.TransContent = chapter.TransContent;

            var bookEntity = await db.Books
                .FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken)
                .ConfigureAwait(false);
            if (bookEntity is not null)
            {
                bookEntity.UpdatedTimestamp = updatedTimestamp;
                bookEntity.ActiveChapterId = chapter.Id;
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task DeleteAsync(
        string bookId,
        string chapterId,
        string activeChapterId,
        long updatedTimestamp,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bookId);
        ArgumentException.ThrowIfNullOrWhiteSpace(chapterId);

        return Task.Run(async () =>
        {
            await using var db = await contextFactory.CreateContextAsync(cancellationToken).ConfigureAwait(false);
            var entity = await db.Chapters.FirstOrDefaultAsync(
                c => c.Id == chapterId && c.BookId == bookId,
                cancellationToken).ConfigureAwait(false);

            if (entity is not null)
                db.Chapters.Remove(entity);

            var bookEntity = await db.Books
                .FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken)
                .ConfigureAwait(false);
            if (bookEntity is not null)
            {
                bookEntity.ActiveChapterId = activeChapterId;
                bookEntity.UpdatedTimestamp = updatedTimestamp;
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task DeleteManyAsync(
        string bookId,
        IReadOnlyList<string> chapterIds,
        string activeChapterId,
        long updatedTimestamp,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bookId);
        ArgumentNullException.ThrowIfNull(chapterIds);
        if (chapterIds.Count == 0)
            return Task.CompletedTask;

        string[] idsCopy = [.. chapterIds];
        return Task.Run(async () =>
        {
            await using var db = await contextFactory.CreateContextAsync(cancellationToken).ConfigureAwait(false);
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            const int chunkSize = 500;
            for (int offset = 0; offset < idsCopy.Length; offset += chunkSize)
            {
                string[] chunk = idsCopy.AsSpan(offset, Math.Min(chunkSize, idsCopy.Length - offset)).ToArray();
                await db.Chapters
                    .Where(c => c.BookId == bookId && chunk.Contains(c.Id))
                    .ExecuteDeleteAsync(cancellationToken)
                    .ConfigureAwait(false);
            }

            var bookEntity = await db.Books
                .FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken)
                .ConfigureAwait(false);
            if (bookEntity is not null)
            {
                bookEntity.ActiveChapterId = activeChapterId;
                bookEntity.UpdatedTimestamp = updatedTimestamp;
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
        }, cancellationToken);
    }
}
