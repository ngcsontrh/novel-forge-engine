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
        var tempRoot = Path.Combine(Path.GetTempPath(), $"nf-tm-test-{Guid.NewGuid():N}");
        var completeDir = Path.Combine(tempRoot, "complete");
        var incompleteDir = Path.Combine(tempRoot, "incomplete");
        var missingDir = Path.Combine(tempRoot, "missing");

        try
        {
            Directory.CreateDirectory(completeDir);
            Directory.CreateDirectory(incompleteDir);
            CreateRequiredModelStubs(completeDir);
            File.WriteAllText(Path.Combine(incompleteDir, "config.json"), "{}");

            using var tm = new TranslatorManager(
            [
                new ModelDefinition("complete", "Complete", completeDir),
                new ModelDefinition("incomplete", "Incomplete", incompleteDir),
                new ModelDefinition("missing", "Missing", missingDir),
            ]);

            var statuses = tm.GetModels();
            Assert.Equal(3, statuses.Count);
            Assert.Contains(statuses, s => s.Id == "complete" && s.Available && !s.Loaded);
            Assert.Contains(statuses, s => s.Id == "incomplete" && !s.Available && !s.Loaded);
            Assert.Contains(statuses, s => s.Id == "missing" && !s.Available && !s.Loaded);
            Assert.Empty(tm.LoadedModels);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void GetModels_DynamicallyDetectsMountedFallbackDirectory()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"nf-tm-live-{Guid.NewGuid():N}");
        var primaryDir = Path.Combine(tempRoot, "int8");
        var fallbackDir = Path.Combine(tempRoot, "fp32");

        try
        {
            using var tm = new TranslatorManager(
            [
                new ModelDefinition("hachimi60", "Hachimi 60", primaryDir, [fallbackDir]),
            ]);

            Assert.False(tm.GetModels()[0].Available);

            Directory.CreateDirectory(fallbackDir);
            CreateRequiredModelStubs(fallbackDir);

            Assert.True(tm.GetModels()[0].Available);
            Assert.Equal(fallbackDir, tm.ResolveAvailableDirectory(
                new ModelDefinition("hachimi60", "Hachimi 60", primaryDir, [fallbackDir])));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void GetOrLoad_ThrowsForUnknownModelOrMissingDirectory()
    {
        var missingDir = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}");
        using var tm = new TranslatorManager([new ModelDefinition("hachimi60", "Hachimi 60", missingDir)]);

        Assert.Throws<KeyNotFoundException>(() => tm.GetOrLoad("nonexistent"));
        Assert.Throws<DirectoryNotFoundException>(() => tm.GetOrLoad("hachimi60"));
    }

    [Fact]
    public void GetModels_PropagatesSupportedLanguagePairs()
    {
        var pairs = new[] { new LanguagePair("zh", "vi") };
        using var tm = new TranslatorManager(
        [
            new ModelDefinition("hachimi60", "Hachimi 60", "/nonexistent", SupportedPairs: pairs),
            new ModelDefinition("generic", "Generic", "/nonexistent"),
        ]);

        var statuses = tm.GetModels();
        var hachimi = Assert.Single(statuses, s => s.Id == "hachimi60");
        var generic = Assert.Single(statuses, s => s.Id == "generic");

        var pair = Assert.Single(hachimi.SupportedPairs);
        Assert.Equal("zh", pair.Source);
        Assert.Equal("vi", pair.Target);
        Assert.Empty(generic.SupportedPairs);
    }

    [Fact]
    public void Constructor_ThrowsWhenNoProvidersProvided()
    {
        Assert.Throws<ArgumentException>(() => new TranslatorManager(
            [new ModelDefinition("hachimi60", "Hachimi 60", "/nonexistent")],
            providers: []));
    }

    [Fact]
    public void GetOrLoad_RoutesToRegisteredProviderAndDisposesTranslator()
    {
        var fakeProvider = new FakeTranslatorProvider("custom-arch");
        var model = new ModelDefinition("custom-model", "Custom Model", "/virtual/model", Architecture: "CUSTOM-ARCH");
        ITranslator loaded;

        using (var tm = new TranslatorManager([model], providers: [fakeProvider]))
        {
            Assert.True(tm.IsModelAvailable("custom-model"));
            loaded = tm.GetOrLoad("custom-model");
            var loadedAgain = tm.GetOrLoad("custom-model");

            Assert.Same(loaded, loadedAgain);
            Assert.Equal(1, fakeProvider.CreateCount);
            Assert.Equal("/virtual/model", fakeProvider.LastOptions?.ModelDirectory);
            Assert.Contains("custom-model", tm.LoadedModels);
        }

        Assert.True(((FakeTranslator)loaded).Disposed);
    }

    [Fact]
    public void GetOrLoad_ThrowsNotSupportedForUnregisteredArchitecture()
    {
        var model = new ModelDefinition("future", "Future Model", "/virtual/model", Architecture: "unregistered-arch");
        using var tm = new TranslatorManager([model]);

        Assert.False(tm.IsModelAvailable("future"));
        Assert.Throws<NotSupportedException>(() => tm.GetOrLoad("future"));
    }

    private static void CreateRequiredModelStubs(string directory)
    {
        string[] files =
        [
            "encoder_model.onnx",
            "decoder_model.onnx",
            "decoder_with_past_model.onnx",
            "config.json",
            "vocab.json",
            "source.spm",
            "target.spm",
        ];

        foreach (var file in files)
            File.WriteAllBytes(Path.Combine(directory, file), []);
    }

    private sealed class FakeTranslatorProvider(string architecture) : ITranslatorProvider
    {
        public string Architecture => architecture;

        public int CreateCount { get; private set; }

        public TranslationOptions? LastOptions { get; private set; }

        public bool HasRequiredFiles(string directory) => !string.IsNullOrWhiteSpace(directory);

        public ITranslator Create(TranslationOptions options)
        {
            CreateCount++;
            LastOptions = options;
            return new FakeTranslator();
        }
    }

    private sealed class FakeTranslator : ITranslator
    {
        public bool Disposed { get; private set; }

        public TranslationResult Translate(
            string text,
            IReadOnlyList<GlossaryEntry>? glossary = null,
            TranslationRequestOptions? requestOptions = null) =>
            new(text, 1, 1, 0);

        public BatchTranslationResult TranslateChapters(
            IReadOnlyList<ChapterInput> chapters,
            IReadOnlyList<GlossaryEntry>? glossary = null,
            TranslationRequestOptions? requestOptions = null) =>
            new([], 0, 0, 0);

        public void Dispose() => Disposed = true;
    }
}
