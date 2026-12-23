using Microsoft.Extensions.DependencyInjection;

namespace NovelForgeEngine.AI.Tests.Extensions;

public sealed class ServiceCollectionExtensionsTests
{
    [Fact]
    public void AddNovelForgeAI_RegistersCoreServicesAsSingletons()
    {
        var services = new ServiceCollection();
        var epOptions = new ExecutionProviderOptions
        {
            Provider = ExecutionProviderKind.Cuda,
            DeviceId = 1,
            FallbackToCpu = true,
        };

        services.AddNovelForgeAI(options =>
        {
            options.Models.Add(new ModelDefinition("hachimi60", "Hachimi 60", "/nonexistent"));
            options.DefaultModelId = "hachimi60";
            options.DefaultBatchSize = 8;
            options.DefaultNumBeams = 2;
            options.ExecutionProvider = epOptions;
        });

        using var provider = services.BuildServiceProvider();

        var mgr1 = provider.GetRequiredService<ITranslatorManager>();
        var mgr2 = provider.GetRequiredService<ITranslatorManager>();
        var svc1 = provider.GetRequiredService<ITranslationService>();
        var svc2 = provider.GetRequiredService<ITranslationService>();

        Assert.Same(mgr1, mgr2);
        Assert.Same(svc1, svc2);
        Assert.Equal("hachimi60", svc1.DefaultModelId);
        Assert.True(svc1.HasModel("hachimi60"));
        Assert.Equal(epOptions, mgr1.ExecutionProviderOptions);
    }

    [Fact]
    public void AddNovelForgeAI_DoesNotOverridePreRegisteredServices()
    {
        var services = new ServiceCollection();
        var customManager = new TranslatorManager([new ModelDefinition("custom", "Custom", "/nonexistent")]);
        services.AddSingleton<ITranslatorManager>(customManager);

        services.AddNovelForgeAI(options =>
        {
            options.Models.Add(new ModelDefinition("hachimi60", "Hachimi 60", "/nonexistent"));
        });

        using var provider = services.BuildServiceProvider();

        var resolved = provider.GetRequiredService<ITranslatorManager>();
        Assert.Same(customManager, resolved);
        Assert.Equal("custom", resolved.DefaultModelId);
    }
}
