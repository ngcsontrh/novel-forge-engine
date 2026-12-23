using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace NovelForgeEngine.AI;

/// <inheritdoc cref="ITranslatorManager" />
internal sealed partial class TranslatorManager : ITranslatorManager
{
    private static readonly string[] RequiredModelFiles =
    [
        "encoder_model.onnx",
        "decoder_model.onnx",
        "decoder_with_past_model.onnx",
        "config.json",
        "vocab.json",
        "source.spm",
        "target.spm",
    ];

    private readonly Dictionary<string, ModelDefinition> _definitions;
    private readonly ConcurrentDictionary<string, OnnxMarianTranslator> _loaded = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _loadLock = new();
    private readonly int _intraOpThreads;
    private readonly int _defaultBatchSize;
    private readonly int _defaultNumBeams;
    private readonly int _defaultMaxNewTokens;
    private readonly ExecutionProviderOptions _executionProvider;
    private readonly ILogger<TranslatorManager>? _logger;

    /// <inheritdoc />
    public string DefaultModelId { get; }

    /// <inheritdoc />
    public ExecutionProviderOptions ExecutionProviderOptions => _executionProvider;

    /// <inheritdoc />
    public IReadOnlyList<string> AvailableExecutionProviders =>
        ExecutionProviderConfigurator.GetAvailableExecutionProviders();

    /// <summary>
    /// Initializes a new <see cref="TranslatorManager"/> with the configured model definitions and defaults.
    /// </summary>
    public TranslatorManager(
        IEnumerable<ModelDefinition> models,
        string? defaultModelId = null,
        int intraOpThreads = 0,
        int defaultBatchSize = 4,
        int defaultNumBeams = 4,
        int defaultMaxNewTokens = 512,
        ExecutionProviderOptions? executionProvider = null,
        ILogger<TranslatorManager>? logger = null)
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
        _executionProvider = executionProvider ?? new ExecutionProviderOptions();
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
                def.SupportedPairs ?? [],
                _loaded.TryGetValue(def.Id, out var loaded) ? loaded.ExecutionProvider : null))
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

            var resolvedDirectory = ResolveAvailableDirectory(def)
                ?? throw new DirectoryNotFoundException(
                    $"Model '{def.Id}' files not found. Expected ONNX and tokenizer files in '{def.Directory}'.");

            var options = new TranslationOptions
            {
                ModelDirectory = resolvedDirectory,
                IntraOpNumThreads = _intraOpThreads,
                BatchSize = _defaultBatchSize,
                NumBeams = _defaultNumBeams,
                MaxNewTokens = _defaultMaxNewTokens,
                EnableT2S = true,
                EnablePostProcessing = true,
                ExecutionProvider = _executionProvider,
            };

            var translator = new OnnxMarianTranslator(
                options,
                _logger is not null
                    ? (provider, ex) => LogExecutionProviderFallback(_logger, def.Id, provider, ex.Message)
                    : null);

            _loaded[def.Id] = translator;
            if (_logger is not null)
                LogModelLoaded(_logger, def.Id, translator.ExecutionProvider);

            return translator;
        }
    }

    internal static string? ResolveAvailableDirectory(ModelDefinition definition)
    {
        if (HasRequiredFiles(definition.Directory))
            return definition.Directory;

        if (definition.FallbackDirectories is not null)
        {
            foreach (var fallback in definition.FallbackDirectories)
            {
                if (HasRequiredFiles(fallback))
                    return fallback;
            }
        }

        return null;
    }

    internal static bool HasRequiredFiles(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            return false;

        foreach (var file in RequiredModelFiles)
        {
            if (!File.Exists(Path.Combine(directory, file)))
                return false;
        }

        return true;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var translator in _loaded.Values)
            translator.Dispose();
        _loaded.Clear();
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Model '{ModelId}' failed to initialize on execution provider '{Provider}'; trying next fallback. Reason: {Reason}")]
    private static partial void LogExecutionProviderFallback(ILogger logger, string modelId, string provider, string reason);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Loaded model '{ModelId}' using execution provider '{Provider}'.")]
    private static partial void LogModelLoaded(ILogger logger, string modelId, string provider);
}
