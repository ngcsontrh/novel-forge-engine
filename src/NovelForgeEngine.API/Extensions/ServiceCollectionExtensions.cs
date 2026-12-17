using NovelForgeEngine.AI;
using NovelForgeEngine.API.BackgroundServices;
using NovelForgeEngine.API.Dtos;
using NovelForgeEngine.API.Services;

namespace NovelForgeEngine.API.Extensions;

/// <summary>
/// Dependency injection registration helpers for <c>NovelForgeEngine.API</c>.
/// </summary>
internal static class ServiceCollectionExtensions
{
    private static readonly LanguagePair[] ZhToViPairs = [new("zh", "vi")];

    private static readonly (string Id, string DisplayName, string RepoFolder, IReadOnlyList<LanguagePair> SupportedPairs)[] SupportedModels =
    [
        ("hachimi60", "Hachimi 60", "HachimiMT-60-QT-ONNX", ZhToViPairs),
        ("hachimi40", "Hachimi 40", "HachimiMT-40-QT-ONNX", ZhToViPairs),
    ];

    private static readonly string[] SupportedDtypes = ["fp32", "int8"];

    /// <summary>
    /// Registers JSON AOT serialization, OpenAPI, <c>NovelForgeEngine.AI</c>, API services,
    /// and optional background model preloading.
    /// </summary>
    public static IServiceCollection AddNovelForgeApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonSerializerContext.Default);
        });

        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "NovelForge Engine API";
                document.Info.Version = "v1";
                document.Info.Description = "Offline Chinese -> Vietnamese novel translation engine powered by ONNX Runtime (.NET NativeAOT).";
                return Task.CompletedTask;
            });
        });

        var defaultModel = (Environment.GetEnvironmentVariable("NOVELFORGE_MODEL")
            ?? configuration["Translation:DefaultModel"]
            ?? "hachimi60").Trim().ToLowerInvariant();
        var defaultDtype = (Environment.GetEnvironmentVariable("NOVELFORGE_DTYPE")
            ?? configuration["Translation:DefaultDtype"]
            ?? "fp32").Trim().ToLowerInvariant();

        var selectionOptions = new ModelSelectionOptions(defaultModel, defaultDtype);
        services.AddSingleton(selectionOptions);

        var (_, _, defaultKey) = selectionOptions.Resolve(defaultModel, defaultDtype);
        var modelDefinitions = BuildModelDefinitions(configuration, defaultKey);

        services.AddNovelForgeAI(options =>
        {
            foreach (var def in modelDefinitions)
                options.Models.Add(def);

            options.DefaultModelId = defaultKey;
            options.IntraOpThreads = int.TryParse(configuration["Translation:IntraOpThreads"], out var t) ? t : 0;
            options.DefaultBatchSize = int.TryParse(configuration["Translation:DefaultBatchSize"], out var bs) ? bs : 4;
            options.DefaultNumBeams = int.TryParse(configuration["Translation:DefaultNumBeams"], out var nb) ? nb : 4;
            options.DefaultMaxNewTokens = int.TryParse(configuration["Translation:DefaultMaxNewTokens"], out var mnt) ? mnt : 512;
            options.MaxConcurrentInferences = int.TryParse(configuration["Translation:MaxConcurrentInferences"], out var mc) ? mc : 1;
        });

        services.AddSingleton<ISystemApiService, SystemApiService>();
        services.AddSingleton<ITranslateApiService, TranslateApiService>();

        if (bool.TryParse(configuration["Translation:PreloadDefaultModel"], out var preload) && preload)
        {
            services.AddHostedService<ModelPreloadHostedService>();
        }

        return services;
    }

    private static List<ModelDefinition> BuildModelDefinitions(IConfiguration config, string defaultKey)
    {
        string? explicitDir = Environment.GetEnvironmentVariable("NOVELFORGE_MODEL_DIR")
            ?? config["Translation:ModelDirectory"];

        var roots = ResolveModelsRoots(config);
        var definitions = new List<ModelDefinition>(SupportedModels.Length * SupportedDtypes.Length);

        foreach (var (id, displayName, repoFolder, supportedPairs) in SupportedModels)
        {
            foreach (var dtype in SupportedDtypes)
            {
                var key = $"{id}:{dtype}";
                var label = $"{displayName} ({dtype.ToUpperInvariant()})";

                if (!string.IsNullOrWhiteSpace(explicitDir) &&
                    key.Equals(defaultKey, StringComparison.OrdinalIgnoreCase))
                {
                    definitions.Add(new ModelDefinition(key, label, Path.GetFullPath(explicitDir), SupportedPairs: supportedPairs));
                    continue;
                }

                var candidates = new List<string>(roots.Count);
                foreach (var root in roots)
                    candidates.Add(Path.GetFullPath(Path.Combine(root, repoFolder, dtype)));

                definitions.Add(new ModelDefinition(key, label, candidates[0], candidates.Skip(1).ToList(), supportedPairs));
            }
        }

        return definitions;
    }

    private static List<string> ResolveModelsRoots(IConfiguration config)
    {
        var roots = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddRoot(string path)
        {
            var full = Path.GetFullPath(path);
            if (seen.Add(full))
                roots.Add(full);
        }

        string? configuredRoot = Environment.GetEnvironmentVariable("NOVELFORGE_MODELS_ROOT")
            ?? config["Translation:ModelsRoot"];
        if (!string.IsNullOrWhiteSpace(configuredRoot))
        {
            AddRoot(configuredRoot);
            return roots;
        }

        AddRoot(Path.Combine(Directory.GetCurrentDirectory(), "models"));
        AddRoot(Path.Combine(AppContext.BaseDirectory, "models"));
        AddRoot(Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "models"));
        AddRoot(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "models"));
        AddRoot("/app/models");
        return roots;
    }
}
