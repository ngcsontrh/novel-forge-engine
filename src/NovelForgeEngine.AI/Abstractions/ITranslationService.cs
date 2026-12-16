namespace NovelForgeEngine.AI;

/// <summary>
/// High-level asynchronous translation service that coordinates inference concurrency
/// and offloads CPU-bound ONNX execution.
/// </summary>
public interface ITranslationService : IDisposable
{
    /// <summary>
    /// Gets the identifier of the default translation model.
    /// </summary>
    string DefaultModelId { get; }

    /// <summary>
    /// Determines whether a model with the specified identifier is registered.
    /// </summary>
    /// <param name="modelId">The model identifier to check.</param>
    /// <returns><c>true</c> if the model is registered; otherwise, <c>false</c>.</returns>
    bool HasModel(string modelId);

    /// <summary>
    /// Translates a single source text into Vietnamese.
    /// </summary>
    /// <param name="text">The Chinese source text to translate.</param>
    /// <param name="modelId">Optional model identifier; uses <see cref="DefaultModelId"/> when omitted.</param>
    /// <param name="glossary">Optional glossary entries for custom term/name replacement.</param>
    /// <param name="requestOptions">Optional per-request decoding overrides (beam count, max tokens, batch size).</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    /// <returns>The translated text along with token and timing metrics.</returns>
    Task<TranslationResult> TranslateAsync(
        string text,
        string? modelId = null,
        IReadOnlyList<GlossaryEntry>? glossary = null,
        TranslationRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Batch-translates multiple chapters together, pooling chunks across chapters for higher throughput.
    /// </summary>
    /// <param name="chapters">Ordered list of chapters to translate.</param>
    /// <param name="modelId">Optional model identifier; uses <see cref="DefaultModelId"/> when omitted.</param>
    /// <param name="glossary">Optional glossary entries applied to all chapters.</param>
    /// <param name="requestOptions">Optional per-request decoding overrides.</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    /// <returns>Per-chapter translations along with aggregated token and timing metrics.</returns>
    Task<BatchTranslationResult> TranslateChaptersAsync(
        IReadOnlyList<ChapterInput> chapters,
        string? modelId = null,
        IReadOnlyList<GlossaryEntry>? glossary = null,
        TranslationRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default);
}
