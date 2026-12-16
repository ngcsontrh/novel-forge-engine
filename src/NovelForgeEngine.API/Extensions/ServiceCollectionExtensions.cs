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

        services.AddOpenApi();

        var modelDir = ResolveModelDirectory(configuration);
        services.AddNovelForgeAI(options =>
        {
            options.Models.Add(new ModelDefinition("hachimi60", "Hachimi 60", modelDir));
            options.DefaultModelId = configuration["Translation:DefaultModel"] ?? "hachimi60";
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

    private static string ResolveModelDirectory(IConfiguration config)
    {
        string? configured = Environment.GetEnvironmentVariable("NOVELFORGE_MODEL_DIR")
            ?? config["Translation:ModelDirectory"];
        if (!string.IsNullOrWhiteSpace(configured))
            return Path.GetFullPath(configured);

        string[] candidates =
        [
            Path.Combine(Directory.GetCurrentDirectory(), "HachimiMT-60-QT-ONNX-FP32"),
            Path.Combine(AppContext.BaseDirectory, "HachimiMT-60-QT-ONNX-FP32"),
            Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", "HachimiMT-60-QT-ONNX-FP32")),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "HachimiMT-60-QT-ONNX-FP32")),
            "/app/models/HachimiMT-60-QT-ONNX-FP32",
        ];

        foreach (var candidate in candidates)
        {
            if (Directory.Exists(candidate))
                return candidate;
        }

        return candidates[0];
    }
}
