using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Data.Repositories;

/// <summary>
/// Persistence operations for <c>Books</c> (including aggregate volumes, chapters, and dictionary loading/saving).
/// </summary>
internal interface IBookRepository
{
    /// <summary>
    /// Loads all saved books with their volumes, chapters, and dictionary entries ordered newest first.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Persisted books.</returns>
    Task<IReadOnlyList<BookProject>> LoadAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts or updates a full book aggregate inside a single transaction.
    /// </summary>
    /// <param name="book">Book project to persist.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task SaveAsync(BookProject book, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates only the book's metadata and cover columns without rewriting volumes or chapters.
    /// </summary>
    /// <param name="book">Book project containing updated metadata.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task UpdateMetadataAsync(BookProject book, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a book and cascades deletion to its volumes, chapters, and dictionary entries.
    /// </summary>
    /// <param name="bookId">Book identifier to delete.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task DeleteAsync(string bookId, CancellationToken cancellationToken = default);
}
