namespace NovelForgeEngine.API.Dtos;

// POST /api/translate

/// <summary>
/// Request payload for translating a single text block via <c>POST /api/translate</c>.
/// </summary>
/// <param name="Text">Source Chinese text to translate.</param>
/// <param name="Model">Optional target model identifier; defaults to the configured default model.</param>
/// <param name="MaxNewTokens">Optional maximum tokens generated per chunk.</param>
/// <param name="NumBeams">Optional beam search width (<c>1</c> for greedy decoding).</param>
/// <param name="BatchSize">Optional number of chunks processed per inference batch.</param>
/// <param name="Glossary">Optional glossary entries for custom term replacement.</param>
internal sealed record TranslateRequestDto(
    string Text,
    string? Model = null,
    int? MaxNewTokens = null,
    int? NumBeams = null,
    int? BatchSize = null,
    IReadOnlyList<GlossaryItemDto>? Glossary = null);

/// <summary>
/// Response payload for single-text and file translation endpoints.
/// </summary>
/// <param name="Model">Model identifier used for translation.</param>
/// <param name="Translation">Translated Vietnamese text.</param>
/// <param name="Chunks">Total chunks processed.</param>
/// <param name="OutputTokens">Total tokens generated.</param>
/// <param name="ElapsedMs">Elapsed inference time in milliseconds.</param>
/// <param name="TokensPerSecond">Effective output throughput in tokens per second.</param>
internal sealed record TranslateResponseDto(
    string Model,
    string Translation,
    int Chunks,
    int OutputTokens,
    long ElapsedMs,
    double TokensPerSecond);

// POST /api/translate/batch

/// <summary>
/// Request payload for translating multiple chapters together via <c>POST /api/translate/batch</c>.
/// </summary>
/// <param name="Chapters">Ordered list of chapters to translate (up to 200 per request).</param>
/// <param name="Model">Optional target model identifier.</param>
/// <param name="MaxNewTokens">Optional maximum tokens generated per chunk.</param>
/// <param name="NumBeams">Optional beam search width.</param>
/// <param name="BatchSize">Optional number of chunks processed per inference batch.</param>
/// <param name="Glossary">Optional glossary entries applied across all chapters.</param>
internal sealed record BatchTranslateRequestDto(
    IReadOnlyList<ChapterRequestDto> Chapters,
    string? Model = null,
    int? MaxNewTokens = null,
    int? NumBeams = null,
    int? BatchSize = null,
    IReadOnlyList<GlossaryItemDto>? Glossary = null);

/// <summary>
/// Response payload for <c>POST /api/translate/batch</c>.
/// </summary>
/// <param name="Model">Model identifier used for translation.</param>
/// <param name="Chapters">Ordered list of translated chapter results.</param>
/// <param name="TotalChunks">Total body chunks processed across all chapters.</param>
/// <param name="TotalOutputTokens">Total tokens generated across all chapters.</param>
/// <param name="ElapsedMs">Total elapsed time in milliseconds.</param>
/// <param name="TokensPerSecond">Overall output throughput in tokens per second.</param>
internal sealed record BatchTranslateResponseDto(
    string Model,
    IReadOnlyList<ChapterResponseDto> Chapters,
    int TotalChunks,
    int TotalOutputTokens,
    long ElapsedMs,
    double TokensPerSecond);

/// <summary>
/// Individual chapter input item within a batch translation request.
/// </summary>
/// <param name="Id">Caller-supplied chapter identifier echoed back in the response.</param>
/// <param name="Text">Chapter body text to translate.</param>
/// <param name="Title">Optional chapter title to translate alongside the body.</param>
internal sealed record ChapterRequestDto(
    string Id,
    string Text,
    string? Title = null);

/// <summary>
/// Individual translated chapter result within a batch translation response.
/// </summary>
/// <param name="Id">Caller-supplied chapter identifier.</param>
/// <param name="Title">Translated chapter title, if a source title was provided.</param>
/// <param name="Translation">Translated chapter body text.</param>
/// <param name="Chunks">Number of body chunks processed for this chapter.</param>
/// <param name="OutputTokens">Total tokens generated for this chapter.</param>
internal sealed record ChapterResponseDto(
    string Id,
    string? Title,
    string Translation,
    int Chunks,
    int OutputTokens);
