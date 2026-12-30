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
    /// <param name="snapshotData">Optional Zstandard-compressed snapshot payload.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task AddAsync(
        string? bookId,
        HistoryEntry entry,
        long createdTimestamp,
        byte[]? snapshotData = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads the Zstandard-compressed snapshot bytes for a single history entry.
    /// </summary>
    /// <param name="historyId">History entry identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The stored snapshot bytes, or <see langword="null"/> if absent.</returns>
    Task<byte[]?> LoadSnapshotAsync(string historyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates an existing edition history snapshot.
    /// </summary>
    /// <param name="historyId">History entry identifier.</param>
    /// <param name="title">Updated snapshot title.</param>
    /// <param name="chapters">Updated chapter count.</param>
    /// <param name="updatedTimestamp">Unix timestamp (seconds) for the overwrite.</param>
    /// <param name="bookId">Optional owning book identifier to update.</param>
    /// <param name="snapshotData">Optional Zstandard-compressed snapshot payload to overwrite.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task UpdateAsync(
        string historyId,
        string title,
        int chapters,
        long updatedTimestamp,
        string? bookId = null,
        byte[]? snapshotData = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes an edition history snapshot from SQLite.
    /// </summary>
    /// <param name="historyId">History entry identifier to remove.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task DeleteAsync(string historyId, CancellationToken cancellationToken = default);
}
