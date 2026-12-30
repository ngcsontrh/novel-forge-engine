namespace NovelForgeEngine.Desktop.Services.Sidecar;

/// <summary>
/// Resolves the path to the <c>NovelForgeEngine.Cli</c> executable and repository working directory.
/// </summary>
internal static class SidecarBinaryLocator
{
    /// <summary>
    /// Locates the <c>NovelForgeEngine.Cli</c> executable and working directory.
    /// </summary>
    /// <returns>
    /// Resolved executable path and working directory, or <c>(null, null)</c> if not found.
    /// </returns>
    public static (string? ExecutablePath, string? WorkingDirectory) Resolve()
    {
        string binaryName = OperatingSystem.IsWindows()
            ? "NovelForgeEngine.Cli.exe"
            : "NovelForgeEngine.Cli";

        // 1. Bundled alongside the Desktop executable (or in a sidecar/ subfolder)
        string baseDir = AppContext.BaseDirectory;
        string besideExe = Path.Combine(baseDir, binaryName);
        if (File.Exists(besideExe))
            return (besideExe, baseDir);

        string inSubfolder = Path.Combine(baseDir, "sidecar", binaryName);
        if (File.Exists(inSubfolder))
            return (inSubfolder, baseDir);

        // 2. Development repo fallback: walk upward looking for NovelForgeEngine.slnx
        string? repoRoot = FindRepoRoot(baseDir);
        if (repoRoot is not null)
        {
            string[] candidateConfigs = ["Debug", "Release"];
            foreach (string config in candidateConfigs)
            {
                string devBinary = Path.Combine(
                    repoRoot,
                    "src",
                    "NovelForgeEngine.Cli",
                    "bin",
                    config,
                    "net11.0",
                    binaryName);
                if (File.Exists(devBinary))
                    return (devBinary, repoRoot);
            }
        }

        return (null, null);
    }

    private static string? FindRepoRoot(string startDirectory)
    {
        var current = new DirectoryInfo(startDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "NovelForgeEngine.slnx")))
                return current.FullName;

            current = current.Parent;
        }

        return null;
    }
}
