using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Services.Dictionary;

/// <summary>
/// Exports per-book dictionary entries as <c>Names_*.txt</c> files in the CLI sidecar dictionary folder.
/// </summary>
internal interface IDictionaryFileExporter
{
    /// <summary>
    /// Gets the resolved <c>Names_*.txt</c> file path for a specific book.
    /// </summary>
    /// <param name="bookId">Unique book identifier.</param>
    /// <param name="bookTitle">Book title used to form the file name.</param>
    /// <returns>Absolute path to the dictionary text file.</returns>
    string GetFilePath(string bookId, string bookTitle);

    /// <summary>
    /// Writes the book's dictionary entries to <c>Names_*.txt</c> in UTF-8 (or deletes the file when empty).
    /// </summary>
    /// <param name="bookId">Unique book identifier.</param>
    /// <param name="bookTitle">Book title used to form the file name.</param>
    /// <param name="entries">Ordered dictionary entries.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The written file path, or <see langword="null"/> if removed because <paramref name="entries"/> is empty.</returns>
    Task<string?> SyncBookDictionaryAsync(
        string bookId,
        string bookTitle,
        IReadOnlyList<DictionaryEntryItem> entries,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the exported <c>Names_*.txt</c> file for a book if it exists.
    /// </summary>
    /// <param name="bookId">Unique book identifier.</param>
    /// <param name="bookTitle">Book title used to form the file name.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task DeleteBookDictionaryAsync(
        string bookId,
        string bookTitle,
        CancellationToken cancellationToken = default);
}
