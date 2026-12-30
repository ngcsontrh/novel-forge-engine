using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Data.Repositories;

/// <summary>
/// Persistence operations for <c>Chapters</c>.
/// </summary>
internal interface IChapterRepository
{
    /// <summary>
    /// Updates a single chapter's edited/translated content, selection, and status in SQLite.
    /// </summary>
    /// <param name="bookId">Owning book identifier.</param>
    /// <param name="chapter">Chapter item containing updated values.</param>
    /// <param name="updatedTimestamp">Unix timestamp (seconds) for the parent book update.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task SaveAsync(
        string bookId,
        ChapterItem chapter,
        long updatedTimestamp,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a chapter from SQLite and updates the owning book's active chapter reference.
    /// </summary>
    /// <param name="bookId">Owning book identifier.</param>
    /// <param name="chapterId">Chapter identifier to remove.</param>
    /// <param name="activeChapterId">New active chapter identifier for the book.</param>
    /// <param name="updatedTimestamp">Unix timestamp (seconds) for the parent book update.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task DeleteAsync(
        string bookId,
        string chapterId,
        string activeChapterId,
        long updatedTimestamp,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes multiple chapters from SQLite in chunked batches and updates the owning book's active chapter reference.
    /// </summary>
    /// <param name="bookId">Owning book identifier.</param>
    /// <param name="chapterIds">Chapter identifiers to remove.</param>
    /// <param name="activeChapterId">New active chapter identifier for the book.</param>
    /// <param name="updatedTimestamp">Unix timestamp (seconds) for the parent book update.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task DeleteManyAsync(
        string bookId,
        IReadOnlyList<string> chapterIds,
        string activeChapterId,
        long updatedTimestamp,
        CancellationToken cancellationToken = default);
}
