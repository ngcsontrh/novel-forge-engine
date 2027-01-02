using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace NovelForgeEngine.AI;

/// <inheritdoc cref="ITranslatorManager" />
internal sealed partial class TranslatorManager : ITranslatorManager
{
    private readonly Dictionary<string, ModelDefinition> _definitions;
    private readonly Dictionary<string, ITranslatorProvider> _providers;
    private readonly ConcurrentDictionary<string, ITranslator> _loaded = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _loadLock = new();
    private readonly int _intraOpThreads;
    private readonly int _defaultBatchSize;
    private readonly int _defaultNumBeams;
    private readonly int _defaultMaxNewTokens;
    private readonly ILogger<TranslatorManager>? _logger;

    /// <inheritdoc />
    public string DefaultModelId { get; }

    /// <summary>
    /// Initializes a new <see cref="TranslatorManager"/> with the configured model definitions, architecture providers, and defaults.
    /// </summary>
    public TranslatorManager(
        IEnumerable<ModelDefinition> models,
        string? defaultModelId = null,
        int intraOpThreads = 0,
        int defaultBatchSize = 4,
        int defaultNumBeams = 4,
        int defaultMaxNewTokens = 512,
        ILogger<TranslatorManager>? logger = null,
        IEnumerable<ITranslatorProvider>? providers = null)
    {
        _definitions = new Dictionary<string, ModelDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var model in models)
            _definitions[model.Id] = model;

        if (_definitions.Count == 0)
            throw new ArgumentException("At least one model definition is required.", nameof(models));

        _providers = new Dictionary<string, ITranslatorProvider>(StringComparer.OrdinalIgnoreCase);
        var providerList = providers ?? [new MarianOptimumTranslatorProvider()];
        foreach (var provider in providerList)
            _providers[provider.Architecture] = provider;

        if (_providers.Count == 0)
            throw new ArgumentException("At least one translator provider is required.", nameof(providers));

        DefaultModelId = defaultModelId is not null && _definitions.ContainsKey(defaultModelId)
            ? defaultModelId
            : _definitions.Keys.First();

        _intraOpThreads = intraOpThreads;
        _defaultBatchSize = defaultBatchSize;
        _defaultNumBeams = defaultNumBeams;
        _defaultMaxNewTokens = defaultMaxNewTokens;
        _logger = logger;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> LoadedModels => _loaded.Keys.ToList();

    /// <inheritdoc />
    public bool HasModel(string modelId) => _definitions.ContainsKey(modelId);

    /// <inheritdoc />
    public bool IsModelAvailable(string? modelId = null)
    {
        var key = string.IsNullOrWhiteSpace(modelId) ? DefaultModelId : modelId;
        return _definitions.TryGetValue(key, out var def)
            && ResolveAvailableDirectory(def) is not null;
    }

    /// <inheritdoc />
    public IReadOnlyList<ModelStatus> GetModels() =>
        _definitions.Values
            .Select(def => new ModelStatus(
                def.Id,
                def.Name,
                ResolveAvailableDirectory(def) is not null,
                _loaded.ContainsKey(def.Id),
                def.SupportedPairs ?? []))
            .ToList();

    /// <inheritdoc />
    public void Preload(string? modelId = null) => _ = GetOrLoad(modelId);

    /// <summary>
    /// Retrieves a loaded translator instance for the specified model, loading it lazily via its registered <see cref="ITranslatorProvider"/>.
    /// </summary>
    /// <param name="modelId">The target model identifier, or <c>null</c> to use <see cref="DefaultModelId"/>.</param>
    /// <returns>The ready-to-use <see cref="ITranslator"/> instance.</returns>
    internal ITranslator GetOrLoad(string? modelId = null)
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

            if (!_providers.TryGetValue(def.Architecture, out var provider))
                throw new NotSupportedException($"No translator provider registered for architecture '{def.Architecture}' (model '{def.Id}').");

            var resolvedDirectory = ResolveAvailableDirectory(def, provider)
                ?? throw new DirectoryNotFoundException(
                    $"Model '{def.Id}' files not found for architecture '{def.Architecture}'. Expected required files in '{def.Directory}'.");

            var options = new TranslationOptions
            {
                ModelDirectory = resolvedDirectory,
                IntraOpNumThreads = _intraOpThreads,
                BatchSize = _defaultBatchSize,
                NumBeams = _defaultNumBeams,
                MaxNewTokens = _defaultMaxNewTokens,
                EnablePostProcessing = true,
            };

            var translator = provider.Create(options);

            _loaded[def.Id] = translator;
            if (_logger is not null)
                LogModelLoaded(_logger, def.Id, def.Architecture);

            return translator;
        }
    }

    internal string? ResolveAvailableDirectory(ModelDefinition definition)
    {
        return _providers.TryGetValue(definition.Architecture, out var provider)
            ? ResolveAvailableDirectory(definition, provider)
            : null;
    }

    internal static string? ResolveAvailableDirectory(ModelDefinition definition, ITranslatorProvider provider)
    {
        if (provider.HasRequiredFiles(definition.Directory))
            return definition.Directory;

        if (definition.FallbackDirectories is not null)
        {
            foreach (var fallback in definition.FallbackDirectories)
            {
                if (provider.HasRequiredFiles(fallback))
                    return fallback;
            }
        }

        return null;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var translator in _loaded.Values)
            translator.Dispose();
        _loaded.Clear();
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Loaded model '{ModelId}' (architecture '{Architecture}') on CPU.")]
    private static partial void LogModelLoaded(ILogger logger, string modelId, string architecture);
}
