namespace NovelForgeEngine.Desktop.Data;

/// <summary>
/// Creates initialized <see cref="NovelForgeDbContext"/> instances for SQLite repositories.
/// </summary>
internal interface INovelDbContextFactory
{
    /// <summary>
    /// Ensures the database schema exists and returns a new <see cref="NovelForgeDbContext"/> instance.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>An initialized <see cref="NovelForgeDbContext"/>.</returns>
    Task<NovelForgeDbContext> CreateContextAsync(CancellationToken cancellationToken = default);
}
