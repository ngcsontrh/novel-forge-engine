using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace NovelForgeEngine.AI;

/// <summary>
/// Dependency injection registration helpers for <c>NovelForgeEngine.AI</c>.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers NovelForgeEngine.AI services into the DI container as Singletons.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="configure">Callback to configure models and default inference parameters.</param>
    /// <returns>The updated <see cref="IServiceCollection"/> for chaining.</returns>
    public static IServiceCollection AddNovelForgeAI(
        this IServiceCollection services,
        Action<NovelForgeAIServiceOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new NovelForgeAIServiceOptions();
        configure(options);

        services.TryAddSingleton(options);

        services.TryAddSingleton(sp =>
        {
            var opts = sp.GetRequiredService<NovelForgeAIServiceOptions>();
            return new TranslatorManager(
                models: opts.Models,
                defaultModelId: opts.DefaultModelId,
                intraOpThreads: opts.IntraOpThreads,
                defaultBatchSize: opts.DefaultBatchSize,
                defaultNumBeams: opts.DefaultNumBeams,
                defaultMaxNewTokens: opts.DefaultMaxNewTokens,
                executionProvider: opts.ExecutionProvider,
                logger: sp.GetService<ILogger<TranslatorManager>>());
        });

        services.TryAddSingleton<ITranslatorManager>(sp => sp.GetRequiredService<TranslatorManager>());

        services.TryAddSingleton<ITranslationService>(sp =>
        {
            var manager = sp.GetRequiredService<TranslatorManager>();
            var opts = sp.GetRequiredService<NovelForgeAIServiceOptions>();
            return new TranslationService(manager, opts.MaxConcurrentInferences);
        });

        services.TryAddSingleton<IDictionaryService>(sp =>
        {
            var opts = sp.GetRequiredService<NovelForgeAIServiceOptions>();
            return new DictionaryService(opts.DictionaryDirectories, sp.GetService<ILogger<DictionaryService>>());
        });

        return services;
    }
}
