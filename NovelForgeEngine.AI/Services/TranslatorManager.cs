using System.Collections.Concurrent;

namespace NovelForgeEngine.AI;

/// <inheritdoc cref="ITranslatorManager" />
internal sealed class TranslatorManager : ITranslatorManager
{
    private readonly Dictionary<string, ModelDefinition> _definitions;
    private readonly ConcurrentDictionary<string, OnnxMarianTranslator> _loaded = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _loadLock = new();
    private readonly int _intraOpThreads;
    private readonly int _defaultBatchSize;
    private readonly int _defaultNumBeams;
    private readonly int _defaultMaxNewTokens;

    /// <inheritdoc />
    public string DefaultModelId { get; }

    /// <summary>
    /// Initializes a new <see cref="TranslatorManager"/> with the configured model definitions and defaults.
    /// </summary>
    public TranslatorManager(
        IEnumerable<ModelDefinition> models,
        string? defaultModelId = null,
        int intraOpThreads = 0,
        int defaultBatchSize = 4,
        int defaultNumBeams = 4,
        int defaultMaxNewTokens = 512)
    {
        _definitions = new Dictionary<string, ModelDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var model in models)
            _definitions[model.Id] = model;

        if (_definitions.Count == 0)
            throw new ArgumentException("At least one model definition is required.", nameof(models));

        DefaultModelId = defaultModelId is not null && _definitions.ContainsKey(defaultModelId)
            ? defaultModelId
            : _definitions.Keys.First();

        _intraOpThreads = intraOpThreads;
        _defaultBatchSize = defaultBatchSize;
        _defaultNumBeams = defaultNumBeams;
        _defaultMaxNewTokens = defaultMaxNewTokens;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> LoadedModels => _loaded.Keys.ToList();

    /// <inheritdoc />
    public bool HasModel(string modelId) => _definitions.ContainsKey(modelId);

    /// <inheritdoc />
    public IReadOnlyList<ModelStatus> GetModels() =>
        _definitions.Values
            .Select(def => new ModelStatus(
                def.Id,
                def.Name,
                Directory.Exists(def.Directory),
                _loaded.ContainsKey(def.Id)))
            .ToList();

    /// <inheritdoc />
    public void Preload(string? modelId = null) => _ = GetOrLoad(modelId);

    /// <summary>
    /// Retrieves a loaded translator instance for the specified model, loading it lazily if needed.
    /// </summary>
    /// <param name="modelId">The target model identifier, or <c>null</c> to use <see cref="DefaultModelId"/>.</param>
    /// <returns>The ready-to-use <see cref="OnnxMarianTranslator"/> instance.</returns>
    internal OnnxMarianTranslator GetOrLoad(string? modelId = null)
    {
        var key = string.IsNullOrWhiteSpace(modelId) ? DefaultModelId : modelId;
        if (!_definitions.TryGetValue(key, out var def))
            throw new KeyNotFoundException($"Unknown model: '{key}'.");

        if (_loaded.TryGetValue(def.Id, out var existing))
            return existing;

        lock (_loadLock)
        {
            if (_loaded.TryGetValue(def.Id, out existing))
                return existing;

            var options = new TranslationOptions
            {
                ModelDirectory = def.Directory,
                IntraOpNumThreads = _intraOpThreads,
                BatchSize = _defaultBatchSize,
                NumBeams = _defaultNumBeams,
                MaxNewTokens = _defaultMaxNewTokens,
                EnableT2S = true,
                EnablePostProcessing = true,
            };

            var translator = new OnnxMarianTranslator(options);
            _loaded[def.Id] = translator;
            return translator;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var translator in _loaded.Values)
            translator.Dispose();
        _loaded.Clear();
    }
}
