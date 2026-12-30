using System.Globalization;

namespace NovelForgeEngine.Cli.Configuration;

/// <summary>
/// Parses command-line arguments into <see cref="CliOptions"/>.
/// </summary>
internal static class CliArgumentParser
{
    /// <summary>
    /// Usage text displayed for <c>--help</c> or invalid arguments.
    /// </summary>
    public const string UsageText = """
        NovelForge Engine CLI Sidecar (JSON Lines over stdin/stdout)

        Usage:
          NovelForgeEngine.Cli [options]

        Options:
          --model <id>              Default model ID (default: hachimi60)
          --dtype <dtype>           Default precision: fp32 | int8 (default: fp32)
          --models-dir <path>       Root folder containing model directories (default: models)
          --dictionary-dir <path>   Folder containing names*.txt dictionary files (default: dictionary)
          --threads <n>             ONNX intra-op thread count, >= 0 (default: 0)
          --batch-size <n>          Default inference batch size, > 0 (default: 4)
          --num-beams <n>           Default beam search width, > 0 (default: 4)
          --max-new-tokens <n>      Default max generated tokens, > 0 (default: 512)
          --max-concurrency <n>     Max concurrent ONNX inferences, > 0 (default: 1)
          --preload                 Preload the default model in the background at startup
          -h, --help                Show this help text and exit

        Stdio JSON Lines methods:
          health, models, dictionary, translate, translate_batch, download_model, cancel, shutdown
        """;

    /// <summary>
    /// Parses <paramref name="args"/> into <see cref="CliOptions"/>.
    /// </summary>
    /// <param name="args">Command-line arguments passed to the process.</param>
    /// <returns>Parsed <see cref="CliOptions"/> or a descriptive error message.</returns>
    public static (CliOptions? Options, string? Error) Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        string defaultModel = "hachimi60";
        string defaultDtype = "fp32";
        string modelsRoot = "models";
        string dictionaryRoot = "dictionary";
        int intraOpThreads = 0;
        int defaultBatchSize = 4;
        int defaultNumBeams = 4;
        int defaultMaxNewTokens = 512;
        int maxConcurrentInferences = 1;
        bool preloadDefaultModel = false;
        bool showHelp = false;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "-h":
                case "--help":
                    showHelp = true;
                    break;

                case "--preload":
                    preloadDefaultModel = true;
                    break;

                case "--model":
                    if (!TryReadValue(args, ref i, arg, out string modelValue, out string? modelErr))
                        return (null, modelErr);
                    defaultModel = modelValue.Trim().ToLowerInvariant();
                    break;

                case "--dtype":
                    if (!TryReadValue(args, ref i, arg, out string dtypeValue, out string? dtypeErr))
                        return (null, dtypeErr);
                    defaultDtype = dtypeValue.Trim().ToLowerInvariant();
                    break;

                case "--models-dir":
                    if (!TryReadValue(args, ref i, arg, out string modelsDirValue, out string? modelsDirErr))
                        return (null, modelsDirErr);
                    modelsRoot = modelsDirValue.Trim();
                    break;

                case "--dictionary-dir":
                    if (!TryReadValue(args, ref i, arg, out string dictDirValue, out string? dictDirErr))
                        return (null, dictDirErr);
                    dictionaryRoot = dictDirValue.Trim();
                    break;

                case "--threads":
                    if (!TryReadInt(args, ref i, arg, minValue: 0, out intraOpThreads, out string? threadsErr))
                        return (null, threadsErr);
                    break;

                case "--batch-size":
                    if (!TryReadInt(args, ref i, arg, minValue: 1, out defaultBatchSize, out string? batchErr))
                        return (null, batchErr);
                    break;

                case "--num-beams":
                    if (!TryReadInt(args, ref i, arg, minValue: 1, out defaultNumBeams, out string? beamsErr))
                        return (null, beamsErr);
                    break;

                case "--max-new-tokens":
                    if (!TryReadInt(args, ref i, arg, minValue: 1, out defaultMaxNewTokens, out string? tokensErr))
                        return (null, tokensErr);
                    break;

                case "--max-concurrency":
                    if (!TryReadInt(args, ref i, arg, minValue: 1, out maxConcurrentInferences, out string? concErr))
                        return (null, concErr);
                    break;

                default:
                    return (null, $"Unknown option: '{arg}'.");
            }
        }

        return (new CliOptions(
            DefaultModel: defaultModel,
            DefaultDtype: defaultDtype,
            ModelsRoot: modelsRoot,
            DictionaryRoot: dictionaryRoot,
            IntraOpThreads: intraOpThreads,
            DefaultBatchSize: defaultBatchSize,
            DefaultNumBeams: defaultNumBeams,
            DefaultMaxNewTokens: defaultMaxNewTokens,
            MaxConcurrentInferences: maxConcurrentInferences,
            PreloadDefaultModel: preloadDefaultModel,
            ShowHelp: showHelp), null);
    }

    private static bool TryReadValue(
        string[] args,
        ref int index,
        string optionName,
        out string value,
        out string? error)
    {
        if (index + 1 >= args.Length)
        {
            value = string.Empty;
            error = $"Option '{optionName}' requires a value.";
            return false;
        }

        string candidate = args[++index];
        if (string.IsNullOrWhiteSpace(candidate))
        {
            value = string.Empty;
            error = $"Option '{optionName}' value must not be empty.";
            return false;
        }

        value = candidate;
        error = null;
        return true;
    }

    private static bool TryReadInt(
        string[] args,
        ref int index,
        string optionName,
        int minValue,
        out int value,
        out string? error)
    {
        if (!TryReadValue(args, ref index, optionName, out string raw, out error))
        {
            value = 0;
            return false;
        }

        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) || value < minValue)
        {
            error = minValue == 0
                ? $"Option '{optionName}' must be a non-negative integer (got '{raw}')."
                : $"Option '{optionName}' must be an integer >= {minValue} (got '{raw}').";
            return false;
        }

        return true;
    }
}
