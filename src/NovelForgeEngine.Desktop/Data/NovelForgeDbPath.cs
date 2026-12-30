namespace NovelForgeEngine.Desktop.Data;

/// <summary>
/// Resolves the portable SQLite database file path next to the application executable.
/// </summary>
internal static class NovelForgeDbPath
{
    /// <summary>
    /// Gets the portable SQLite database path under <see cref="AppContext.BaseDirectory"/>
    /// (<c>data/novelforge.db</c>) and ensures the directory exists.
    /// </summary>
    /// <returns>Absolute path to <c>data/novelforge.db</c>.</returns>
    public static string GetDefaultDatabasePath()
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "data");
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, "novelforge.db");
    }
}
