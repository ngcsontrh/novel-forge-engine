using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Data.Repositories;

/// <summary>
/// Persistence operations for key-value application settings in <c>AppSettings</c>.
/// </summary>
internal interface ISettingsRepository
{
    /// <summary>
    /// Loads the typed <see cref="AppSettings"/> snapshot from SQLite, falling back to defaults for missing keys.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The loaded settings snapshot.</returns>
    Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists all values in <paramref name="settings"/> to SQLite inside a transaction.
    /// </summary>
    /// <param name="settings">Settings snapshot to save.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the raw string value for an arbitrary setting key, or <see langword="null"/> if not found.
    /// </summary>
    /// <param name="key">Setting key.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The stored string value, or <see langword="null"/>.</returns>
    Task<string?> GetRawAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts or updates a raw string value for an arbitrary setting key.
    /// </summary>
    /// <param name="key">Setting key.</param>
    /// <param name="value">Setting value.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task SetRawAsync(string key, string value, CancellationToken cancellationToken = default);
}
