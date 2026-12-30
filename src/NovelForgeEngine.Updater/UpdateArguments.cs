using System.Globalization;

namespace NovelForgeEngine.Updater;

/// <summary>
/// Parsed command-line arguments passed to <c>NovelForgeEngine.Updater</c>.
/// </summary>
/// <param name="ProcessId">Parent process ID to wait on before replacing files (<c>0</c> skips waiting).</param>
/// <param name="PackagePath">Path to the downloaded <c>.zip</c> or <c>.tar.gz</c> update archive.</param>
/// <param name="TargetDirectory">Application installation directory to update in place.</param>
/// <param name="ExecutableName">Executable file name (no directory segments) to relaunch after applying the update.</param>
/// <param name="CleanupDirectory">Optional staging directory or file to remove after applying the update.</param>
internal sealed record UpdateArguments(
    int ProcessId,
    string PackagePath,
    string TargetDirectory,
    string ExecutableName,
    string? CleanupDirectory)
{
    /// <summary>Option name for the parent process ID.</summary>
    public const string PidOption = "--pid";

    /// <summary>Option name for the update archive path (<c>.zip</c> or <c>.tar.gz</c>).</summary>
    public const string PackageOption = "--package";

    /// <summary>Option name for the target application directory.</summary>
    public const string TargetOption = "--target";

    /// <summary>Option name for the executable name to relaunch.</summary>
    public const string ExeOption = "--exe";

    /// <summary>Option name for the optional staging directory to clean up.</summary>
    public const string CleanupOption = "--cleanup";

    /// <summary>
    /// Attempts to parse updater command-line arguments.
    /// </summary>
    /// <param name="args">Raw command-line arguments.</param>
    /// <param name="arguments">Parsed argument record when valid; otherwise <see langword="null"/>.</param>
    /// <param name="errorMessage">Validation error message when parsing fails.</param>
    /// <returns><see langword="true"/> when arguments are valid; otherwise <see langword="false"/>.</returns>
    public static bool TryParse(string[] args, out UpdateArguments? arguments, out string errorMessage)
    {
        ArgumentNullException.ThrowIfNull(args);

        arguments = null;
        int processId = 0;
        string? packagePath = null;
        string? targetDirectory = null;
        string? executableName = null;
        string? cleanupDirectory = null;

        for (int i = 0; i < args.Length; i++)
        {
            string option = args[i];
            if (i + 1 >= args.Length)
            {
                errorMessage = $"Missing value for option '{option}'.";
                return false;
            }

            string value = args[++i];
            switch (option)
            {
                case PidOption:
                    if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out processId) ||
                        processId < 0)
                    {
                        errorMessage = $"Invalid process ID '{value}'.";
                        return false;
                    }

                    break;

                case PackageOption:
                    packagePath = value;
                    break;

                case TargetOption:
                    targetDirectory = value;
                    break;

                case ExeOption:
                    executableName = value;
                    break;

                case CleanupOption:
                    cleanupDirectory = value;
                    break;

                default:
                    errorMessage = $"Unknown option '{option}'.";
                    return false;
            }
        }

        if (string.IsNullOrWhiteSpace(packagePath))
        {
            errorMessage = $"Missing required {PackageOption} option.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(targetDirectory))
        {
            errorMessage = $"Missing required {TargetOption} option.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(executableName))
        {
            errorMessage = $"Missing required {ExeOption} option.";
            return false;
        }

        string normalizedExeName = Path.GetFileName(executableName);
        if (!string.Equals(normalizedExeName, executableName, StringComparison.Ordinal) ||
            executableName.IndexOfAny(['\\', '/']) >= 0)
        {
            errorMessage = $"The {ExeOption} option must be a file name without directory segments.";
            return false;
        }

        arguments = new UpdateArguments(
            processId,
            packagePath,
            targetDirectory,
            executableName,
            string.IsNullOrWhiteSpace(cleanupDirectory) ? null : cleanupDirectory);
        errorMessage = string.Empty;
        return true;
    }

    /// <summary>
    /// Builds a command-line argument list from a parsed <see cref="UpdateArguments"/> instance.
    /// </summary>
    /// <param name="arguments">Arguments to serialize.</param>
    /// <returns>Ordered argument tokens suitable for <see cref="System.Diagnostics.ProcessStartInfo.ArgumentList"/>.</returns>
    public static IReadOnlyList<string> BuildArgumentList(UpdateArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        var result = new List<string>(10)
        {
            PidOption,
            arguments.ProcessId.ToString(CultureInfo.InvariantCulture),
            PackageOption,
            arguments.PackagePath,
            TargetOption,
            arguments.TargetDirectory,
            ExeOption,
            arguments.ExecutableName
        };

        if (!string.IsNullOrWhiteSpace(arguments.CleanupDirectory))
        {
            result.Add(CleanupOption);
            result.Add(arguments.CleanupDirectory);
        }

        return result;
    }
}
