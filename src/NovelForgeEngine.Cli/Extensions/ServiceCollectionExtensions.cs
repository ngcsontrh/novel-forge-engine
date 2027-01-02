using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using NovelForgeEngine.AI;
using NovelForgeEngine.Cli.Configuration;
using NovelForgeEngine.Cli.Services;

namespace NovelForgeEngine.Cli.Extensions;

/// <summary>
/// Dependency injection registration helpers for <c>NovelForgeEngine.Cli</c>.
/// </summary>
internal static class ServiceCollectionExtensions
{
    private static readonly LanguagePair[] ZhToViPairs = [new("zh", "vi")];

    private static readonly (string Id, string DisplayName, string RepoFolder, string Architecture, string[] Dtypes, IReadOnlyList<LanguagePair> SupportedPairs)[] SupportedModels =
    [
        ("hachimi60", "Hachimi 60", "HachimiMT-60-QT-ONNX", ModelArchitectures.MarianOptimum, ["fp32", "int8"], ZhToViPairs),
        ("hachimi40", "Hachimi 40", "HachimiMT-40-QT-ONNX", ModelArchitectures.MarianOptimum, ["fp32", "int8"], ZhToViPairs),
        ("hachimi2-30", "Hachimi2 30", "Hachimi2-30-QT", ModelArchitectures.Hachimi2, ["int8"], ZhToViPairs),
    ];

    /// <summary>
    /// Registers stderr-only logging, <c>NovelForgeEngine.AI</c>, and sidecar server services.
    /// </summary>
    public static IServiceCollection AddNovelForgeCli(this IServiceCollection services, CliOptions cliOptions)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(cliOptions);

        services.AddLogging(static builder =>
        {
            builder.SetMinimumLevel(LogLevel.Information);
            builder.AddSimpleConsole(static options =>
            {
                options.SingleLine = true;
                options.TimestampFormat = "HH:mm:ss ";
            });
            builder.Services.Configure<ConsoleLoggerOptions>(static options =>
            {
                // Route all logs to stderr so stdout carries strictly JSON Lines responses.
                options.LogToStandardErrorThreshold = LogLevel.Trace;
            });
        });

        var selectionOptions = new ModelSelectionOptions(cliOptions.DefaultModel, cliOptions.DefaultDtype);
        services.AddSingleton(selectionOptions);

        var (_, _, defaultKey) = selectionOptions.Resolve(cliOptions.DefaultModel, cliOptions.DefaultDtype);
        string resolvedModelsRoot = Path.GetFullPath(cliOptions.ModelsRoot);
        string resolvedDictionaryRoot = Path.GetFullPath(cliOptions.DictionaryRoot);
        var modelDefinitions = BuildModelDefinitions(resolvedModelsRoot);

        services.AddNovelForgeAI(options =>
        {
            foreach (var def in modelDefinitions)
                options.Models.Add(def);

            options.DictionaryDirectories.Add(resolvedDictionaryRoot);

            options.DefaultModelId = defaultKey;
            options.IntraOpThreads = cliOptions.IntraOpThreads;
            options.DefaultBatchSize = cliOptions.DefaultBatchSize;
            options.DefaultNumBeams = cliOptions.DefaultNumBeams;
            options.DefaultMaxNewTokens = cliOptions.DefaultMaxNewTokens;
            options.MaxConcurrentInferences = cliOptions.MaxConcurrentInferences;
        });

        services.AddSingleton(new ModelStorageOptions(resolvedModelsRoot));

        services.AddSingleton(static _ =>
        {
            var handler = new HttpClientHandler { AllowAutoRedirect = true };
            var client = new HttpClient(handler, disposeHandler: true)
            {
                Timeout = TimeSpan.FromMinutes(30),
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("NovelForgeEngine-Downloader/1.0");
            return client;
        });

        services.AddSingleton<IModelDownloadService, ModelDownloadService>();
        services.AddSingleton<ISidecarDispatcher, SidecarDispatcher>();
        services.AddSingleton<ModelPreloadRunner>();
        services.AddSingleton<SidecarServer>();

        return services;
    }

    private static List<ModelDefinition> BuildModelDefinitions(string modelsRoot)
    {
        var definitions = new List<ModelDefinition>(SupportedModels.Length * 2);

        foreach (var (id, displayName, repoFolder, architecture, dtypes, supportedPairs) in SupportedModels)
        {
            foreach (string dtype in dtypes)
            {
                string key = $"{id}:{dtype}";
                string label = $"{displayName} ({dtype.ToUpperInvariant()})";
                string modelDir = Path.GetFullPath(Path.Combine(modelsRoot, repoFolder, dtype));
                definitions.Add(new ModelDefinition(key, label, modelDir, SupportedPairs: supportedPairs, Architecture: architecture));
            }
        }

        return definitions;
    }
}
