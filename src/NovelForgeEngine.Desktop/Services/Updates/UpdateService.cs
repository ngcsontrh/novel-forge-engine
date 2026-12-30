using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NovelForgeEngine.Desktop.Services.Updates;

/// <summary>
/// Default GitHub Releases implementation of <see cref="IUpdateService"/>.
/// Filters for <c>desktop-v*</c> tags so independent <c>api-v*</c> and <c>cli-v*</c> releases are ignored.
/// </summary>
internal sealed class UpdateService : IUpdateService
{
    private const string RepositoryOwner = "ngcsontrh";
    private const string RepositoryName = "novel-forge-engine";
    private const string ReleasesApiUrl = $"https://api.github.com/repos/{RepositoryOwner}/{RepositoryName}/releases?per_page=30";
    private const string DesktopTagPrefix = "desktop-v";
    private const string ChecksumsAssetName = "SHA256SUMS.txt";
    private const int DownloadBufferSize = 81920;

    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateService"/>.
    /// </summary>
    /// <param name="httpClient">Optional <see cref="HttpClient"/> for dependency injection or testing.</param>
    public UpdateService(HttpClient? httpClient = null)
    {
        CurrentVersion = ResolveCurrentVersion();
        CurrentVersionDisplay = $"v{CurrentVersion}";

        if (httpClient is not null)
        {
            _httpClient = httpClient;
            _ownsHttpClient = false;
        }
        else
        {
            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(30)
            };
            _httpClient.DefaultRequestHeaders.UserAgent.Add(
                new ProductInfoHeaderValue("NovelForgeEngine-Desktop", CurrentVersion.ToString()));
            _httpClient.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            _ownsHttpClient = true;
        }
    }

    /// <inheritdoc />
    public ReleaseVersion CurrentVersion { get; }

    /// <inheritdoc />
    public string CurrentVersionDisplay { get; }

    /// <inheritdoc />
    public async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        using var request = new HttpRequestMessage(HttpMethod.Get, ReleasesApiUrl);
        using var response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        _ = response.EnsureSuccessStatusCode();

        await using Stream contentStream = await response.Content
            .ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);
        GitHubReleaseDto[]? releases = await JsonSerializer
            .DeserializeAsync(contentStream, UpdateJsonSerializerContext.Default.GitHubReleaseDtoArray, cancellationToken)
            .ConfigureAwait(false);

        UpdateReleaseInfo? latestRelease = SelectLatestDesktopRelease(releases, GetExpectedArchiveSuffix());
        if (latestRelease is null)
        {
            return new UpdateCheckResult(false, CurrentVersion, null);
        }

        return new UpdateCheckResult(
            latestRelease.Version > CurrentVersion,
            CurrentVersion,
            latestRelease);
    }

    /// <inheritdoc />
    public async Task<string> DownloadUpdatePackageAsync(
        UpdateReleaseInfo release,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(release);

        if (release.PackageDownloadUrl is null || string.IsNullOrWhiteSpace(release.PackageAssetName))
        {
            throw new InvalidOperationException(
                $"No portable archive asset was found for {GetCurrentRuntimeIdentifier()}.");
        }

        string stagingDirectory = Path.Combine(
            Path.GetTempPath(),
            $"NovelForgeEngine-Update-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(stagingDirectory);

        string packageFileName = Path.GetFileName(release.PackageAssetName);
        string packagePath = Path.Combine(stagingDirectory, packageFileName);

        try
        {
            using var response = await _httpClient
                .GetAsync(release.PackageDownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            _ = response.EnsureSuccessStatusCode();

            long? totalBytes = response.Content.Headers.ContentLength;
            await using (Stream sourceStream = await response.Content
                .ReadAsStreamAsync(cancellationToken)
                .ConfigureAwait(false))
            await using (var destinationStream = new FileStream(
                packagePath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                DownloadBufferSize,
                useAsync: true))
            {
                var buffer = new byte[DownloadBufferSize];
                long totalRead = 0;

                while (true)
                {
                    int bytesRead = await sourceStream
                        .ReadAsync(buffer, cancellationToken)
                        .ConfigureAwait(false);
                    if (bytesRead == 0)
                    {
                        break;
                    }

                    await destinationStream
                        .WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken)
                        .ConfigureAwait(false);
                    totalRead += bytesRead;

                    if (totalBytes is > 0)
                    {
                        double percentage = Math.Clamp(totalRead * 100.0 / totalBytes.Value, 0, 100);
                        progress?.Report(percentage);
                    }
                }
            }

            if (release.ChecksumsDownloadUrl is not null)
            {
                await VerifyChecksumAsync(
                    packagePath,
                    packageFileName,
                    release.ChecksumsDownloadUrl,
                    cancellationToken).ConfigureAwait(false);
            }

            progress?.Report(100);
            return packagePath;
        }
        catch
        {
            CleanupDirectoryBestEffort(stagingDirectory);
            throw;
        }
    }

    /// <inheritdoc />
    public bool TryLaunchUpdaterAndApply(string packagePath, out string errorMessage)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(packagePath) || !File.Exists(packagePath))
        {
            errorMessage = "The downloaded update package could not be found.";
            return false;
        }

        string updaterExecutableName = GetUpdaterExecutableName();
        string targetDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory));
        string sourceUpdaterPath = Path.Combine(targetDirectory, updaterExecutableName);
        if (!File.Exists(sourceUpdaterPath))
        {
            errorMessage = $"{updaterExecutableName} was not found in the application directory.";
            return false;
        }

        string executableName = Path.GetFileName(Environment.ProcessPath) ?? GetDefaultDesktopExecutableName();
        string? cleanupDirectory = Path.GetDirectoryName(packagePath);
        string stagedUpdaterDirectory = Path.Combine(
            Path.GetTempPath(),
            $"NovelForgeEngine-Updater-{Guid.NewGuid():N}");
        string stagedUpdaterPath = Path.Combine(stagedUpdaterDirectory, updaterExecutableName);

        try
        {
            _ = Directory.CreateDirectory(stagedUpdaterDirectory);
            File.Copy(sourceUpdaterPath, stagedUpdaterPath, overwrite: true);

            if (!OperatingSystem.IsWindows())
            {
                UnixFileMode sourceMode = File.GetUnixFileMode(sourceUpdaterPath);
                File.SetUnixFileMode(
                    stagedUpdaterPath,
                    sourceMode | UnixFileMode.UserExecute);
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = stagedUpdaterPath,
                WorkingDirectory = stagedUpdaterDirectory,
                UseShellExecute = false
            };

            startInfo.ArgumentList.Add("--pid");
            startInfo.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
            startInfo.ArgumentList.Add("--package");
            startInfo.ArgumentList.Add(packagePath);
            startInfo.ArgumentList.Add("--target");
            startInfo.ArgumentList.Add(targetDirectory);
            startInfo.ArgumentList.Add("--exe");
            startInfo.ArgumentList.Add(executableName);
            if (!string.IsNullOrWhiteSpace(cleanupDirectory))
            {
                startInfo.ArgumentList.Add("--cleanup");
                startInfo.ArgumentList.Add(cleanupDirectory);
            }

            if (Process.Start(startInfo) is null)
            {
                errorMessage = $"Failed to start {updaterExecutableName}.";
                return false;
            }

            errorMessage = string.Empty;
            return true;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or Win32Exception)
        {
            CleanupDirectoryBestEffort(stagedUpdaterDirectory);
            errorMessage = exception.Message;
            return false;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    internal static UpdateReleaseInfo? SelectLatestDesktopRelease(
        IReadOnlyList<GitHubReleaseDto>? releases,
        string expectedAssetSuffix)
    {
        if (releases is null || releases.Count == 0)
        {
            return null;
        }

        UpdateReleaseInfo? best = null;
        foreach (GitHubReleaseDto release in releases)
        {
            if (release.Draft || release.Prerelease)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(release.TagName) ||
                !release.TagName.StartsWith(DesktopTagPrefix, StringComparison.OrdinalIgnoreCase) ||
                !ReleaseVersion.TryParse(release.TagName, out ReleaseVersion parsedVersion))
            {
                continue;
            }

            if (best is not null && parsedVersion <= best.Version)
            {
                continue;
            }

            Uri releaseUrl = Uri.TryCreate(release.HtmlUrl, UriKind.Absolute, out Uri? parsedReleaseUrl)
                ? parsedReleaseUrl
                : new Uri($"https://github.com/{RepositoryOwner}/{RepositoryName}/releases/tag/{release.TagName}");

            GitHubAssetDto? packageAsset = null;
            GitHubAssetDto? checksumsAsset = null;

            if (release.Assets is not null)
            {
                foreach (GitHubAssetDto asset in release.Assets)
                {
                    if (string.IsNullOrWhiteSpace(asset.Name) || string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl))
                    {
                        continue;
                    }

                    if (packageAsset is null &&
                        asset.Name.EndsWith(expectedAssetSuffix, StringComparison.OrdinalIgnoreCase))
                    {
                        packageAsset = asset;
                    }
                    else if (checksumsAsset is null &&
                        string.Equals(asset.Name, ChecksumsAssetName, StringComparison.OrdinalIgnoreCase))
                    {
                        checksumsAsset = asset;
                    }
                }
            }

            Uri? packageDownloadUrl = packageAsset is not null &&
                Uri.TryCreate(packageAsset.BrowserDownloadUrl, UriKind.Absolute, out Uri? parsedPackageUrl)
                    ? parsedPackageUrl
                    : null;
            Uri? checksumsDownloadUrl = checksumsAsset is not null &&
                Uri.TryCreate(checksumsAsset.BrowserDownloadUrl, UriKind.Absolute, out Uri? parsedChecksumsUrl)
                    ? parsedChecksumsUrl
                    : null;

            best = new UpdateReleaseInfo(
                release.TagName,
                parsedVersion,
                releaseUrl,
                packageDownloadUrl,
                packageAsset?.Name,
                checksumsDownloadUrl);
        }

        return best;
    }

    internal static bool TryFindExpectedSha256(string checksumsContent, string assetFileName, out string expectedHash)
    {
        expectedHash = string.Empty;
        if (string.IsNullOrWhiteSpace(checksumsContent) || string.IsNullOrWhiteSpace(assetFileName))
        {
            return false;
        }

        using var reader = new StringReader(checksumsContent);
        while (reader.ReadLine() is { } line)
        {
            string trimmed = line.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                continue;
            }

            int separatorIndex = trimmed.IndexOfAny([' ', '\t']);
            if (separatorIndex <= 0)
            {
                continue;
            }

            string hashPart = trimmed[..separatorIndex].Trim();
            string namePart = trimmed[(separatorIndex + 1)..].Trim().TrimStart('*');
            if (string.Equals(namePart, assetFileName, StringComparison.OrdinalIgnoreCase) &&
                hashPart.Length == 64)
            {
                expectedHash = hashPart;
                return true;
            }
        }

        return false;
    }

    internal static string GetCurrentRuntimeIdentifier()
    {
        string osPrefix = OperatingSystem.IsWindows()
            ? "win"
            : OperatingSystem.IsMacOS()
                ? "osx"
                : "linux";

        string arch = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.Arm64 => "arm64",
            Architecture.X86 => "x86",
            _ => "x64"
        };

        return $"{osPrefix}-{arch}";
    }

    internal static string GetExpectedArchiveSuffix()
    {
        string ext = OperatingSystem.IsWindows() ? "zip" : "tar.gz";
        return $"-{GetCurrentRuntimeIdentifier()}.{ext}";
    }

    private static string GetUpdaterExecutableName() =>
        OperatingSystem.IsWindows() ? "NovelForgeEngine.Updater.exe" : "NovelForgeEngine.Updater";

    private static string GetDefaultDesktopExecutableName() =>
        OperatingSystem.IsWindows() ? "NovelForgeEngine.Desktop.exe" : "NovelForgeEngine.Desktop";

    private async Task VerifyChecksumAsync(
        string packagePath,
        string packageFileName,
        Uri checksumsDownloadUrl,
        CancellationToken cancellationToken)
    {
        string checksumsContent = await _httpClient
            .GetStringAsync(checksumsDownloadUrl, cancellationToken)
            .ConfigureAwait(false);

        if (!TryFindExpectedSha256(checksumsContent, packageFileName, out string expectedHash))
        {
            return;
        }

        await using FileStream stream = File.OpenRead(packagePath);
        byte[] actualHashBytes = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        string actualHash = Convert.ToHexStringLower(actualHashBytes);

        if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Downloaded update package failed SHA-256 checksum verification.");
        }
    }

    private static ReleaseVersion ResolveCurrentVersion()
    {
        Assembly assembly = typeof(UpdateService).Assembly;
        string? informationalVersion = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;
        if (ReleaseVersion.TryParse(informationalVersion, out ReleaseVersion parsedInformational))
        {
            return parsedInformational;
        }

        Version? assemblyVersion = assembly.GetName().Version;
        return assemblyVersion is not null
            ? new ReleaseVersion(
                assemblyVersion.Major,
                assemblyVersion.Minor,
                Math.Max(0, assemblyVersion.Build),
                Math.Max(0, assemblyVersion.Revision))
            : new ReleaseVersion(1, 0, 0);
    }

    private static void CleanupDirectoryBestEffort(string directoryPath)
    {
        try
        {
            if (Directory.Exists(directoryPath))
            {
                Directory.Delete(directoryPath, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Ignore temp cleanup errors.
        }
    }
}

/// <summary>
/// Subset of a GitHub Release API payload.
/// </summary>
internal sealed class GitHubReleaseDto
{
    /// <summary>Git tag name for the release.</summary>
    [JsonPropertyName("tag_name")]
    public string? TagName { get; set; }

    /// <summary>Web URL of the release page.</summary>
    [JsonPropertyName("html_url")]
    public string? HtmlUrl { get; set; }

    /// <summary>Whether the release is a draft.</summary>
    [JsonPropertyName("draft")]
    public bool Draft { get; set; }

    /// <summary>Whether the release is marked as a prerelease.</summary>
    [JsonPropertyName("prerelease")]
    public bool Prerelease { get; set; }

    /// <summary>Assets uploaded to the release.</summary>
    [JsonPropertyName("assets")]
    public GitHubAssetDto[]? Assets { get; set; }
}

/// <summary>
/// Subset of a GitHub Release asset API payload.
/// </summary>
internal sealed class GitHubAssetDto
{
    /// <summary>Asset file name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>Direct download URL for the asset.</summary>
    [JsonPropertyName("browser_download_url")]
    public string? BrowserDownloadUrl { get; set; }
}

/// <summary>
/// Source-generated JSON serialization context for GitHub Releases API payloads (zero reflection).
/// </summary>
[JsonSerializable(typeof(GitHubReleaseDto[]))]
[JsonSerializable(typeof(GitHubReleaseDto))]
internal sealed partial class UpdateJsonSerializerContext : JsonSerializerContext;
