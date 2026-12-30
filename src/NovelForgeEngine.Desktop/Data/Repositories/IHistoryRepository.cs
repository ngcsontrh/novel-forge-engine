using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Data.Repositories;

/// <summary>
/// Persistence operations for <c>HistoryEntries</c>.
/// </summary>
internal interface IHistoryRepository
{
    /// <summary>
    /// Loads all saved edition history snapshots ordered newest first.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Persisted history entries.</returns>
    Task<IReadOnlyList<HistoryEntry>> LoadAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists a new edition history snapshot.
    /// </summary>
    /// <param name="bookId">Optional owning book identifier.</param>
    /// <param name="entry">History entry to insert.</param>
    /// <param name="createdTimestamp">Unix timestamp (seconds) for sorting.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task AddAsync(
        string? bookId,
        HistoryEntry entry,
        long createdTimestamp,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates an existing edition history snapshot.
    /// </summary>
    /// <param name="historyId">History entry identifier.</param>
    /// <param name="title">Updated snapshot title.</param>
    /// <param name="chapters">Updated chapter count.</param>
    /// <param name="updatedTimestamp">Unix timestamp (seconds) for the overwrite.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task UpdateAsync(
        string historyId,
        string title,
        int chapters,
        long updatedTimestamp,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes an edition history snapshot from SQLite.
    /// </summary>
    /// <param name="historyId">History entry identifier to remove.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task DeleteAsync(string historyId, CancellationToken cancellationToken = default);
}
