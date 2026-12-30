using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Data.Repositories;

/// <summary>
/// Persistence operations for <c>DictionaryEntries</c>.
/// </summary>
internal interface IDictionaryRepository
{
    /// <summary>
    /// Replaces all dictionary entries for a book inside SQLite.
    /// </summary>
    /// <param name="bookId">Owning book identifier.</param>
    /// <param name="entries">Ordered dictionary entries to save.</param>
    /// <param name="updatedTimestamp">Unix timestamp (seconds) for the parent book update.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task SaveAllAsync(
        string bookId,
        IReadOnlyList<DictionaryEntryItem> entries,
        long updatedTimestamp,
        CancellationToken cancellationToken = default);
}
