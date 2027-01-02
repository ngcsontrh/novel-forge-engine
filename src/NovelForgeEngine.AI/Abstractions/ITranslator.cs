namespace NovelForgeEngine.AI;

/// <summary>
/// Executes translation for a loaded model instance, independent of the underlying ONNX graph architecture.
/// </summary>
internal interface ITranslator : IDisposable
{
    /// <summary>
    /// Translates a single text payload with optional glossary replacement and decoding overrides.
    /// </summary>
    /// <param name="text">Source text to translate.</param>
    /// <param name="glossary">Optional glossary entries to preserve during translation.</param>
    /// <param name="requestOptions">Optional per-request decoding overrides.</param>
    /// <returns>The translation result including output text, chunk count, token count, and elapsed time.</returns>
    TranslationResult Translate(
        string text,
        IReadOnlyList<GlossaryEntry>? glossary = null,
        TranslationRequestOptions? requestOptions = null);

    /// <summary>
    /// Batch-translates multiple chapters at once, pooling chunks across chapters to saturate inference batches.
    /// </summary>
    /// <param name="chapters">Chapters to translate.</param>
    /// <param name="glossary">Optional glossary entries to preserve during translation.</param>
    /// <param name="requestOptions">Optional per-request decoding overrides.</param>
    /// <returns>The batch translation result for all input chapters.</returns>
    BatchTranslationResult TranslateChapters(
        IReadOnlyList<ChapterInput> chapters,
        IReadOnlyList<GlossaryEntry>? glossary = null,
        TranslationRequestOptions? requestOptions = null);
}
