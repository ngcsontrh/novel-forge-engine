namespace NovelForgeEngine.AI.Tests.Services;

public sealed class TranslatorManagerTests
{
    [Fact]
    public void Constructor_ThrowsWhenNoModelsProvided()
    {
        Assert.Throws<ArgumentException>(() => new TranslatorManager([]));
    }

    [Fact]
    public void DefaultModelId_UsesConfiguredOrFallsBackToFirst()
    {
        var models = new[]
        {
            new ModelDefinition("m1", "Model 1", "/nonexistent/m1"),
            new ModelDefinition("m2", "Model 2", "/nonexistent/m2"),
        };

        using var tmExplicit = new TranslatorManager(models, defaultModelId: "m2");
        using var tmFallback = new TranslatorManager(models, defaultModelId: "unknown");

        Assert.Equal("m2", tmExplicit.DefaultModelId);
        Assert.Equal("m1", tmFallback.DefaultModelId);
    }

    [Fact]
    public void HasModel_IsCaseInsensitive()
    {
        using var tm = new TranslatorManager([new ModelDefinition("hachimi60", "Hachimi 60", "/nonexistent")]);

        Assert.True(tm.HasModel("hachimi60"));
        Assert.True(tm.HasModel("HACHIMI60"));
        Assert.False(tm.HasModel("other"));
    }

    [Fact]
    public void GetModels_ReportsAvailabilityAndLoadedState()
    {
        var existingDir = Path.GetTempPath();
        var missingDir = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}");

        using var tm = new TranslatorManager(
        [
            new ModelDefinition("exists", "Exists", existingDir),
            new ModelDefinition("missing", "Missing", missingDir),
        ]);

        var statuses = tm.GetModels();
        Assert.Equal(2, statuses.Count);
        Assert.Contains(statuses, s => s.Id == "exists" && s.Available && !s.Loaded);
        Assert.Contains(statuses, s => s.Id == "missing" && !s.Available && !s.Loaded);
        Assert.Empty(tm.LoadedModels);
    }

    [Fact]
    public void GetOrLoad_ThrowsForUnknownModelOrMissingDirectory()
    {
        var missingDir = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}");
        using var tm = new TranslatorManager([new ModelDefinition("hachimi60", "Hachimi 60", missingDir)]);

        Assert.Throws<KeyNotFoundException>(() => tm.GetOrLoad("nonexistent"));
        Assert.Throws<DirectoryNotFoundException>(() => tm.GetOrLoad("hachimi60"));
    }
}
