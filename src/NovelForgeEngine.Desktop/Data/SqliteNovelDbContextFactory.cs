using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace NovelForgeEngine.Desktop.Data;

/// <summary>
/// Thread-safe factory that initializes the SQLite schema once and creates per-operation
/// <see cref="NovelForgeDbContext"/> instances.
/// </summary>
internal sealed class SqliteNovelDbContextFactory : INovelDbContextFactory, IDisposable
{
    private readonly DbContextOptions<NovelForgeDbContext> _options;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private bool _initialized;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteNovelDbContextFactory"/> class.
    /// </summary>
    /// <param name="databasePath">Path to the SQLite database file.</param>
    public SqliteNovelDbContextFactory(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        string? directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        _options = new DbContextOptionsBuilder<NovelForgeDbContext>()
            .UseSqlite($"Data Source={databasePath}")
            .Options;
    }

    /// <inheritdoc />
    public async Task<NovelForgeDbContext> CreateContextAsync(CancellationToken cancellationToken = default)
    {
        if (!_initialized)
        {
            await _initLock.WaitAsync(cancellationToken);
            try
            {
                if (!_initialized)
                {
                    await using var initDb = new NovelForgeDbContext(_options);
                    await initDb.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);
                    await initDb.Database.ExecuteSqlRawAsync(
                        """
                        CREATE TABLE IF NOT EXISTS "AppSettings" (
                            "Key" TEXT NOT NULL CONSTRAINT "PK_AppSettings" PRIMARY KEY,
                            "Value" TEXT NOT NULL,
                            "UpdatedTimestamp" INTEGER NOT NULL
                        );
                        """,
                        cancellationToken).ConfigureAwait(false);
                    await EnsureColumnAsync(initDb, "Books", "OriginalCoverBytes", "BLOB NULL", cancellationToken).ConfigureAwait(false);
                    await EnsureColumnAsync(initDb, "Books", "OriginalCoverWidth", "INTEGER NOT NULL DEFAULT 0", cancellationToken).ConfigureAwait(false);
                    await EnsureColumnAsync(initDb, "Books", "OriginalCoverHeight", "INTEGER NOT NULL DEFAULT 0", cancellationToken).ConfigureAwait(false);
                    await EnsureColumnAsync(initDb, "HistoryEntries", "SnapshotData", "BLOB NULL", cancellationToken).ConfigureAwait(false);
                    _initialized = true;
                }
            }
            finally
            {
                _initLock.Release();
            }
        }

        return new NovelForgeDbContext(_options);
    }

    /// <inheritdoc />
    public void Dispose() => _initLock.Dispose();

    /// <summary>
    /// Formats a Unix timestamp (seconds) as a local display string.
    /// </summary>
    /// <param name="unixSeconds">Unix timestamp in seconds.</param>
    /// <returns>Formatted <c>dd/MM/yyyy HH:mm</c> string, or empty when non-positive.</returns>
    internal static string FormatTimestamp(long unixSeconds) =>
        unixSeconds <= 0
            ? string.Empty
            : DateTimeOffset.FromUnixTimeSeconds(unixSeconds)
                .ToLocalTime()
                .ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

    private static async Task EnsureColumnAsync(
        NovelForgeDbContext db,
        string tableName,
        string columnName,
        string columnDefinition,
        CancellationToken cancellationToken)
    {
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open)
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

        bool tableExists = false;
        await using (var checkCmd = conn.CreateCommand())
        {
            checkCmd.CommandText = $"PRAGMA table_info(\"{tableName}\");";
            await using var reader = await checkCmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                tableExists = true;
                if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
                    return;
            }
        }

        if (!tableExists)
            return;

        await using var alterCmd = conn.CreateCommand();
        alterCmd.CommandText = $"ALTER TABLE \"{tableName}\" ADD COLUMN \"{columnName}\" {columnDefinition};";
        await alterCmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }
}
