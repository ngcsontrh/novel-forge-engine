namespace NovelForgeEngine.AI;

/// <summary>
/// Result of translating a single text payload.
/// </summary>
/// <param name="Text">The translated output text.</param>
/// <param name="ChunkCount">Total number of chunks processed.</param>
/// <param name="OutputTokens">Total number of tokens generated.</param>
/// <param name="ElapsedMs">Wall-clock inference duration in milliseconds.</param>
public sealed record TranslationResult(
    string Text,
    int ChunkCount,
    int OutputTokens,
    double ElapsedMs)
{
    /// <summary>
    /// Gets the effective generation throughput in output tokens per second.
    /// </summary>
    public double TokensPerSecond => ElapsedMs > 0 ? OutputTokens / (ElapsedMs / 1000.0) : 0;
}

/// <summary>
/// Represents a single chapter submitted for batch translation.
/// </summary>
/// <param name="Id">Caller-supplied chapter identifier preserved in the response.</param>
/// <param name="Text">The chapter body text to translate.</param>
/// <param name="Title">Optional chapter title to translate alongside the body.</param>
public sealed record ChapterInput(
    string Id,
    string Text,
    string? Title = null);

/// <summary>
/// Translation result for an individual chapter within a batch operation.
/// </summary>
/// <param name="Id">Caller-supplied chapter identifier.</param>
/// <param name="Title">Translated chapter title, if a source title was provided.</param>
/// <param name="Translation">Translated chapter body text.</param>
/// <param name="ChunkCount">Number of body chunks processed for this chapter.</param>
/// <param name="OutputTokens">Total tokens generated for this chapter (including title).</param>
public sealed record ChapterTranslationResult(
    string Id,
    string? Title,
    string Translation,
    int ChunkCount,
    int OutputTokens);

/// <summary>
/// Aggregated result of a multi-chapter batch translation.
/// </summary>
/// <param name="Chapters">Ordered list of translated chapters.</param>
/// <param name="TotalChunks">Total chunks processed across all chapters.</param>
/// <param name="TotalOutputTokens">Total tokens generated across all chapters.</param>
/// <param name="ElapsedMs">Total wall-clock duration in milliseconds.</param>
public sealed record BatchTranslationResult(
    IReadOnlyList<ChapterTranslationResult> Chapters,
    int TotalChunks,
    int TotalOutputTokens,
    double ElapsedMs)
{
    /// <summary>
    /// Gets the overall generation throughput in output tokens per second.
    /// </summary>
    public double TokensPerSecond => ElapsedMs > 0 ? TotalOutputTokens / (ElapsedMs / 1000.0) : 0;
}
