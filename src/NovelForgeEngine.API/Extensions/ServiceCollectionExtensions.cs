using System.Globalization;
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
                document.Info.Description =
                    "Offline Chinese -> Vietnamese novel translation engine powered by ONNX Runtime " +
                    "(cross-platform CPU and GPU acceleration via CUDA, TensorRT, WebGPU [Vulkan/D3D12/Metal], and OpenVINO) on .NET NativeAOT.";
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
        var executionProviderOptions = BuildExecutionProviderOptions(configuration);
        var dictionaryRoots = ResolveDictionaryRoots(configuration);

        services.AddNovelForgeAI(options =>
        {
            foreach (var def in modelDefinitions)
                options.Models.Add(def);

            foreach (var root in dictionaryRoots)
                options.DictionaryDirectories.Add(root);

            options.DefaultModelId = defaultKey;
            options.IntraOpThreads = int.TryParse(configuration["Translation:IntraOpThreads"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var t) ? t : 0;
            options.DefaultBatchSize = int.TryParse(configuration["Translation:DefaultBatchSize"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var bs) ? bs : 4;
            options.DefaultNumBeams = int.TryParse(configuration["Translation:DefaultNumBeams"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var nb) ? nb : 4;
            options.DefaultMaxNewTokens = int.TryParse(configuration["Translation:DefaultMaxNewTokens"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var mnt) ? mnt : 512;
            options.MaxConcurrentInferences = int.TryParse(configuration["Translation:MaxConcurrentInferences"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var mc) ? mc : 1;
            options.ExecutionProvider = executionProviderOptions;
        });

        services.AddSingleton<ISystemApiService, SystemApiService>();
        services.AddSingleton<ITranslateApiService, TranslateApiService>();
        services.AddSingleton<IDictionaryApiService, DictionaryApiService>();

        if (bool.TryParse(configuration["Translation:PreloadDefaultModel"], out var preload) && preload)
        {
            services.AddHostedService<ModelPreloadHostedService>();
        }

        return services;
    }

    private static ExecutionProviderOptions BuildExecutionProviderOptions(IConfiguration configuration)
    {
        string? rawProvider = GetFirstNonWhitespace(
            Environment.GetEnvironmentVariable("NOVELFORGE_EXECUTION_PROVIDER"),
            Environment.GetEnvironmentVariable("NOVELFORGE_DEVICE"),
            configuration["Translation:ExecutionProvider"]);
        var provider = ExecutionProviderParser.ParseOrThrow(rawProvider ?? "auto");

        string? rawDeviceId = GetFirstNonWhitespace(
            Environment.GetEnvironmentVariable("NOVELFORGE_GPU_DEVICE_ID"),
            configuration["Translation:GpuDeviceId"]);
        int deviceId = 0;
        if (rawDeviceId is not null)
        {
            if (!int.TryParse(rawDeviceId, NumberStyles.Integer, CultureInfo.InvariantCulture, out deviceId) || deviceId < 0)
                throw new ArgumentOutOfRangeException(nameof(configuration), rawDeviceId, "GPU device ID must be a non-negative integer.");
        }

        string? deviceType = GetFirstNonWhitespace(
            Environment.GetEnvironmentVariable("NOVELFORGE_GPU_DEVICE_TYPE"),
            configuration["Translation:GpuDeviceType"]);

        string? rawMemLimit = GetFirstNonWhitespace(
            Environment.GetEnvironmentVariable("NOVELFORGE_GPU_MEMORY_LIMIT_MB"),
            configuration["Translation:GpuMemoryLimitMb"]);
        long? gpuMemoryLimitMb = null;
        if (rawMemLimit is not null)
        {
            if (!long.TryParse(rawMemLimit, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsedMemLimit) || parsedMemLimit <= 0)
                throw new ArgumentOutOfRangeException(nameof(configuration), rawMemLimit, "GPU memory limit (MB) must be a positive integer.");
            gpuMemoryLimitMb = parsedMemLimit;
        }

        string? rawFallback = GetFirstNonWhitespace(
            Environment.GetEnvironmentVariable("NOVELFORGE_FALLBACK_TO_CPU"),
            configuration["Translation:FallbackToCpu"]);
        bool fallbackToCpu = rawFallback is null || !bool.TryParse(rawFallback, out bool parsedFallback) || parsedFallback;
        if (rawFallback is not null && !bool.TryParse(rawFallback, out _))
            throw new FormatException($"Invalid boolean value '{rawFallback}' for FallbackToCpu.");

        string? rawProviderOptions = GetFirstNonWhitespace(
            Environment.GetEnvironmentVariable("NOVELFORGE_EP_OPTIONS"),
            configuration["Translation:ExecutionProviderOptions"]);
        var providerOptions = ExecutionProviderParser.ParseProviderOptions(rawProviderOptions);

        return new ExecutionProviderOptions
        {
            Provider = provider,
            DeviceId = deviceId,
            DeviceType = deviceType,
            GpuMemoryLimitMb = gpuMemoryLimitMb,
            FallbackToCpu = fallbackToCpu,
            ProviderOptions = providerOptions,
        };
    }

    private static string? GetFirstNonWhitespace(params ReadOnlySpan<string?> values)
    {
        foreach (string? value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
                return value.Trim();
        }

        return null;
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
        string? configuredRoot = Environment.GetEnvironmentVariable("NOVELFORGE_MODELS_ROOT")
            ?? config["Translation:ModelsRoot"];
        return ResolveCandidateRoots(configuredRoot, "models");
    }

    private static List<string> ResolveDictionaryRoots(IConfiguration config)
    {
        string? configuredRoot = Environment.GetEnvironmentVariable("NOVELFORGE_DICTIONARY_ROOT")
            ?? config["Dictionary:Directory"];
        return ResolveCandidateRoots(configuredRoot, "dictionary");
    }

    private static List<string> ResolveCandidateRoots(string? configuredRoot, string folderName)
    {
        var roots = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddRoot(string path)
        {
            var full = Path.GetFullPath(path);
            if (seen.Add(full))
                roots.Add(full);
        }

        if (!string.IsNullOrWhiteSpace(configuredRoot))
        {
            AddRoot(configuredRoot);
            return roots;
        }

        AddRoot(Path.Combine(Directory.GetCurrentDirectory(), folderName));
        AddRoot(Path.Combine(AppContext.BaseDirectory, folderName));
        AddRoot(Path.Combine(Directory.GetCurrentDirectory(), "..", "..", folderName));
        AddRoot(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", folderName));
        AddRoot($"/app/{folderName}");
        return roots;
    }
}
