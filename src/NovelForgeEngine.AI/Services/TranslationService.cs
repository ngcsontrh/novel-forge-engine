namespace NovelForgeEngine.AI;

/// <inheritdoc cref="ITranslationService" />
internal sealed class TranslationService : ITranslationService
{
    private readonly TranslatorManager _manager;
    private readonly SemaphoreSlim _inferenceGate;

    /// <summary>
    /// Initializes a new <see cref="TranslationService"/> with the specified model manager and concurrency limit.
    /// </summary>
    /// <param name="manager">The underlying model manager.</param>
    /// <param name="maxConcurrency">Maximum number of concurrent ONNX inference runs allowed.</param>
    public TranslationService(TranslatorManager manager, int maxConcurrency = 1)
    {
        _manager = manager;
        _inferenceGate = new SemaphoreSlim(Math.Max(1, maxConcurrency), Math.Max(1, maxConcurrency));
    }

    /// <inheritdoc />
    public string DefaultModelId => _manager.DefaultModelId;

    /// <inheritdoc />
    public bool HasModel(string modelId) => _manager.HasModel(modelId);

    /// <inheritdoc />
    public async Task<TranslationResult> TranslateAsync(
        string text,
        string? modelId = null,
        IReadOnlyList<GlossaryEntry>? glossary = null,
        TranslationRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default)
    {
        await _inferenceGate.WaitAsync(cancellationToken);
        try
        {
            var translator = _manager.GetOrLoad(modelId);
            return await Task.Run(() => translator.Translate(text, glossary, requestOptions), cancellationToken);
        }
        finally
        {
            _inferenceGate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<BatchTranslationResult> TranslateChaptersAsync(
        IReadOnlyList<ChapterInput> chapters,
        string? modelId = null,
        IReadOnlyList<GlossaryEntry>? glossary = null,
        TranslationRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default)
    {
        await _inferenceGate.WaitAsync(cancellationToken);
        try
        {
            var translator = _manager.GetOrLoad(modelId);
            return await Task.Run(() => translator.TranslateChapters(chapters, glossary, requestOptions), cancellationToken);
        }
        finally
        {
            _inferenceGate.Release();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _inferenceGate.Dispose();
    }
}
