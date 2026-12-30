namespace NovelForgeEngine.Desktop.Services.Updates;

/// <summary>
/// Checks GitHub Releases for Desktop updates, downloads archives with SHA-256 verification, and launches the out-of-process updater.
/// </summary>
internal interface IUpdateService : IDisposable
{
    /// <summary>
    /// Gets the parsed version of the running Desktop application.
    /// </summary>
    ReleaseVersion CurrentVersion { get; }

    /// <summary>
    /// Gets the display string for the running Desktop application version (e.g., <c>v0.1.0</c>).
    /// </summary>
    string CurrentVersionDisplay { get; }

    /// <summary>
    /// Queries GitHub Releases for the latest stable <c>desktop-v*</c> release.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Update check result comparing the latest release against <see cref="CurrentVersion"/>.</returns>
    Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads the update archive for <paramref name="release"/> to a temporary staging directory and verifies its SHA-256 checksum when available.
    /// </summary>
    /// <param name="release">Release metadata containing the package asset URL.</param>
    /// <param name="progress">Optional progress reporter (0 to 100).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Absolute path to the downloaded archive file.</returns>
    Task<string> DownloadUpdatePackageAsync(
        UpdateReleaseInfo release,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Copies the bundled updater binary to a temp directory and launches it to replace the running app once it exits.
    /// </summary>
    /// <param name="packagePath">Absolute path to the downloaded update archive.</param>
    /// <param name="errorMessage">Error description if launching fails.</param>
    /// <returns><see langword="true"/> if the updater process was started; otherwise <see langword="false"/>.</returns>
    bool TryLaunchUpdaterAndApply(string packagePath, out string errorMessage);
}
