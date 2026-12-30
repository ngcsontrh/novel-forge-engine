using Microsoft.EntityFrameworkCore;
using NovelForgeEngine.Desktop.Entities;
using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Data.Repositories;

/// <summary>
/// EF Core SQLite implementation of <see cref="IHistoryRepository"/>.
/// </summary>
internal sealed class SqliteHistoryRepository(INovelDbContextFactory contextFactory) : IHistoryRepository
{
    /// <inheritdoc />
    public Task<IReadOnlyList<HistoryEntry>> LoadAllAsync(CancellationToken cancellationToken = default) =>
        Task.Run<IReadOnlyList<HistoryEntry>>(async () =>
        {
            await using var db = await contextFactory.CreateContextAsync(cancellationToken).ConfigureAwait(false);
            var entities = await db.HistoryEntries
                .AsNoTracking()
                .OrderByDescending(h => h.CreatedTimestamp)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            return entities
                .Select(h => new HistoryEntry(
                    h.Id,
                    h.Title,
                    h.Source,
                    h.Chapters,
                    SqliteNovelDbContextFactory.FormatTimestamp(h.CreatedTimestamp)))
                .ToList();
        }, cancellationToken);

    /// <inheritdoc />
    public Task AddAsync(
        string? bookId,
        HistoryEntry entry,
        long createdTimestamp,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return Task.Run(async () =>
        {
            await using var db = await contextFactory.CreateContextAsync(cancellationToken).ConfigureAwait(false);
            db.HistoryEntries.Add(new HistoryEntryEntity
            {
                Id = entry.Id,
                BookId = bookId,
                Title = entry.Title,
                Source = entry.Source,
                Chapters = entry.Chapters,
                CreatedTimestamp = createdTimestamp,
            });

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task UpdateAsync(
        string historyId,
        string title,
        int chapters,
        long updatedTimestamp,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historyId);

        return Task.Run(async () =>
        {
            await using var db = await contextFactory.CreateContextAsync(cancellationToken).ConfigureAwait(false);
            var entity = await db.HistoryEntries
                .FirstOrDefaultAsync(h => h.Id == historyId, cancellationToken)
                .ConfigureAwait(false);
            if (entity is null)
                return;

            entity.Title = title;
            entity.Chapters = chapters;
            entity.CreatedTimestamp = updatedTimestamp;
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task DeleteAsync(string historyId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historyId);

        return Task.Run(async () =>
        {
            await using var db = await contextFactory.CreateContextAsync(cancellationToken).ConfigureAwait(false);
            var entity = await db.HistoryEntries
                .FirstOrDefaultAsync(h => h.Id == historyId, cancellationToken)
                .ConfigureAwait(false);
            if (entity is null)
                return;

            db.HistoryEntries.Remove(entity);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }, cancellationToken);
    }
}
