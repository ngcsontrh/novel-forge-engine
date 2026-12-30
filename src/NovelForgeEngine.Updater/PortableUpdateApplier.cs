using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;

namespace NovelForgeEngine.Updater;

/// <summary>
/// Applies portable <c>.zip</c> and <c>.tar.gz</c> update archives in place with path-traversal protection and retries.
/// </summary>
internal static class PortableUpdateApplier
{
    private const int DefaultRetryAttempts = 20;
    private static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// Waits for the parent process to exit within the specified timeout.
    /// </summary>
    /// <param name="processId">Process ID to wait for (<c>0</c> or negative returns immediately).</param>
    /// <param name="timeout">Maximum duration to wait.</param>
    /// <returns><see langword="true"/> if the process exited or does not exist; otherwise <see langword="false"/>.</returns>
    public static bool WaitForProcessExit(int processId, TimeSpan timeout)
    {
        if (processId <= 0)
        {
            return true;
        }

        try
        {
            using var process = Process.GetProcessById(processId);
            if (process.HasExited)
            {
                return true;
            }

            return process.WaitForExit((int)Math.Clamp(timeout.TotalMilliseconds, 0, int.MaxValue));
        }
        catch (ArgumentException)
        {
            // Process already exited.
            return true;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    /// <summary>
    /// Extracts a <c>.zip</c> or <c>.tar.gz</c> update archive into <paramref name="targetDirectory"/>.
    /// </summary>
    /// <param name="packagePath">Path to the archive file.</param>
    /// <param name="targetDirectory">Destination installation directory.</param>
    /// <param name="maxRetryAttempts">Maximum retry attempts per file when locked by the OS.</param>
    /// <param name="retryDelay">Delay between retry attempts.</param>
    public static void ApplyPackage(
        string packagePath,
        string targetDirectory,
        int maxRetryAttempts = DefaultRetryAttempts,
        TimeSpan? retryDelay = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packagePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetDirectory);

        if (!File.Exists(packagePath))
        {
            throw new FileNotFoundException("Update package was not found.", packagePath);
        }

        TimeSpan delay = retryDelay ?? DefaultRetryDelay;
        string fullTargetDirectory = Path.GetFullPath(targetDirectory);
        _ = Directory.CreateDirectory(fullTargetDirectory);

        string targetPrefix = fullTargetDirectory.EndsWith(Path.DirectorySeparatorChar)
            ? fullTargetDirectory
            : fullTargetDirectory + Path.DirectorySeparatorChar;

        if (packagePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            ApplyZipArchive(packagePath, fullTargetDirectory, targetPrefix, maxRetryAttempts, delay);
            return;
        }

        if (packagePath.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase) ||
            packagePath.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase))
        {
            ApplyTarGzArchive(packagePath, fullTargetDirectory, targetPrefix, maxRetryAttempts, delay);
            return;
        }

        throw new NotSupportedException($"Unsupported update package format: '{Path.GetFileName(packagePath)}'.");
    }

    /// <summary>
    /// Launches the updated executable from <paramref name="targetDirectory"/>.
    /// </summary>
    /// <param name="targetDirectory">Application installation directory.</param>
    /// <param name="executableName">Executable file name inside <paramref name="targetDirectory"/>.</param>
    public static void LaunchUpdatedExecutable(string targetDirectory, string executableName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(executableName);

        string fullTargetDirectory = Path.GetFullPath(targetDirectory);
        string executablePath = Path.Combine(fullTargetDirectory, executableName);
        if (!File.Exists(executablePath))
        {
            throw new FileNotFoundException("Updated executable was not found.", executablePath);
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            WorkingDirectory = fullTargetDirectory,
            UseShellExecute = false
        };

        _ = Process.Start(startInfo);
    }

    /// <summary>
    /// Removes a temporary directory or file, ignoring I/O and permission errors.
    /// </summary>
    /// <param name="path">Directory or file path to remove.</param>
    public static void CleanupBestEffort(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
            else if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Best-effort temp cleanup.
        }
    }

    private static void ApplyZipArchive(
        string packagePath,
        string fullTargetDirectory,
        string targetPrefix,
        int maxRetryAttempts,
        TimeSpan retryDelay)
    {
        using var archive = ZipFile.OpenRead(packagePath);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.FullName))
            {
                continue;
            }

            string destinationPath = ResolveSafeDestinationPath(fullTargetDirectory, targetPrefix, entry.FullName);

            if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
            {
                _ = Directory.CreateDirectory(destinationPath);
                continue;
            }

            EnsureParentDirectory(destinationPath);
            ExtractWithRetry(
                tempDestination => entry.ExtractToFile(tempDestination, overwrite: true),
                destinationPath,
                unixMode: null,
                maxRetryAttempts,
                retryDelay);
        }
    }

    private static void ApplyTarGzArchive(
        string packagePath,
        string fullTargetDirectory,
        string targetPrefix,
        int maxRetryAttempts,
        TimeSpan retryDelay)
    {
        using var fileStream = File.OpenRead(packagePath);
        using var gzipStream = new GZipStream(fileStream, CompressionMode.Decompress);
        using var tarReader = new TarReader(gzipStream);

        while (tarReader.GetNextEntry() is { } entry)
        {
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue;
            }

            string normalizedName = entry.Name;
            if (normalizedName.StartsWith("./", StringComparison.Ordinal))
            {
                normalizedName = normalizedName[2..];
            }

            if (string.IsNullOrEmpty(normalizedName) || string.Equals(normalizedName, ".", StringComparison.Ordinal))
            {
                continue;
            }

            string destinationPath = ResolveSafeDestinationPath(fullTargetDirectory, targetPrefix, normalizedName);

            if (entry.EntryType == TarEntryType.Directory)
            {
                _ = Directory.CreateDirectory(destinationPath);
                continue;
            }

            if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile))
            {
                continue;
            }

            EnsureParentDirectory(destinationPath);
            UnixFileMode? unixMode = !OperatingSystem.IsWindows() && entry.Mode != UnixFileMode.None
                ? entry.Mode
                : null;

            ExtractWithRetry(
                tempDestination => entry.ExtractToFile(tempDestination, overwrite: true),
                destinationPath,
                unixMode,
                maxRetryAttempts,
                retryDelay);
        }
    }

    private static string ResolveSafeDestinationPath(string fullTargetDirectory, string targetPrefix, string entryName)
    {
        string destinationPath = Path.GetFullPath(Path.Combine(fullTargetDirectory, entryName));
        StringComparison pathComparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        if (!destinationPath.StartsWith(targetPrefix, pathComparison))
        {
            throw new InvalidDataException($"Archive entry '{entryName}' resolves outside the target directory.");
        }

        return destinationPath;
    }

    private static void EnsureParentDirectory(string destinationPath)
    {
        string? parentDirectory = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(parentDirectory))
        {
            _ = Directory.CreateDirectory(parentDirectory);
        }
    }

    private static void ExtractWithRetry(
        Action<string> extractAction,
        string destinationPath,
        UnixFileMode? unixMode,
        int maxRetryAttempts,
        TimeSpan retryDelay)
    {
        int attempts = Math.Max(1, maxRetryAttempts);
        string tempDestination = destinationPath + ".updating";

        for (int attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                extractAction(tempDestination);
                if (!OperatingSystem.IsWindows() && unixMode.HasValue)
                {
                    File.SetUnixFileMode(tempDestination, unixMode.Value);
                }

                File.Move(tempDestination, destinationPath, overwrite: true);
                return;
            }
            catch (Exception exception) when (
                attempt < attempts &&
                exception is IOException or UnauthorizedAccessException)
            {
                CleanupBestEffort(tempDestination);
                Thread.Sleep(retryDelay);
            }
            catch
            {
                CleanupBestEffort(tempDestination);
                throw;
            }
        }
    }
}
