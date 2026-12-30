using System.Globalization;

namespace NovelForgeEngine.Updater;

/// <summary>
/// Entry point for the out-of-process self-updater binary.
/// </summary>
internal static class Program
{
    private static readonly TimeSpan ParentExitTimeout = TimeSpan.FromSeconds(30);

    private static int Main(string[] args)
    {
        if (!UpdateArguments.TryParse(args, out UpdateArguments? arguments, out string parseError) || arguments is null)
        {
            WriteLog($"Invalid updater arguments: {parseError}");
            return 2;
        }

        try
        {
            if (!PortableUpdateApplier.WaitForProcessExit(arguments.ProcessId, ParentExitTimeout))
            {
                WriteLog($"Timed out waiting for process {arguments.ProcessId} to exit.");
                return 3;
            }

            PortableUpdateApplier.ApplyPackage(arguments.PackagePath, arguments.TargetDirectory);
            PortableUpdateApplier.CleanupBestEffort(arguments.CleanupDirectory ?? arguments.PackagePath);
            PortableUpdateApplier.LaunchUpdatedExecutable(arguments.TargetDirectory, arguments.ExecutableName);
            return 0;
        }
        catch (Exception exception)
        {
            WriteLog($"Update failed: {exception}");
            return 1;
        }
    }

    private static void WriteLog(string message)
    {
        try
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(localAppData))
            {
                return;
            }

            string logDirectory = Path.Combine(localAppData, "NovelForgeEngine");
            _ = Directory.CreateDirectory(logDirectory);

            string logPath = Path.Combine(logDirectory, "updater.log");
            string timestamp = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            File.AppendAllText(logPath, $"[{timestamp}] {message}{Environment.NewLine}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Ignore logging failures in headless updater process.
        }
    }
}
