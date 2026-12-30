using Microsoft.EntityFrameworkCore;
using NovelForgeEngine.Desktop.Entities;
using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Data.Repositories;

/// <summary>
/// EF Core SQLite implementation of <see cref="IDictionaryRepository"/>.
/// </summary>
internal sealed class SqliteDictionaryRepository(INovelDbContextFactory contextFactory) : IDictionaryRepository
{
    /// <inheritdoc />
    public Task SaveAllAsync(
        string bookId,
        IReadOnlyList<DictionaryEntryItem> entries,
        long updatedTimestamp,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bookId);
        ArgumentNullException.ThrowIfNull(entries);

        return Task.Run(async () =>
        {
            await using var db = await contextFactory.CreateContextAsync(cancellationToken).ConfigureAwait(false);
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            await db.DictionaryEntries
                .Where(d => d.BookId == bookId)
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);

            bool previousAutoDetect = db.ChangeTracker.AutoDetectChangesEnabled;
            db.ChangeTracker.AutoDetectChangesEnabled = false;
            try
            {
                var entities = new DictionaryEntryEntity[entries.Count];
                for (int i = 0; i < entries.Count; i++)
                {
                    entities[i] = new DictionaryEntryEntity
                    {
                        BookId = bookId,
                        SortOrder = i,
                        Source = entries[i].Source,
                        Target = entries[i].Target,
                    };
                }

                db.DictionaryEntries.AddRange(entities);
            }
            finally
            {
                db.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
            }

            var bookEntity = await db.Books
                .FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken)
                .ConfigureAwait(false);
            if (bookEntity is not null)
                bookEntity.UpdatedTimestamp = updatedTimestamp;

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
        }, cancellationToken);
    }
}
