namespace NovelForgeEngine.API.Dtos;

// POST /api/translate

/// <summary>
/// Request payload for translating a single text block via <c>POST /api/translate</c>.
/// </summary>
/// <param name="Text">Source Chinese text to translate.</param>
/// <param name="Title">Optional title to translate alongside the text.</param>
/// <param name="Model">Optional target model identifier; defaults to the configured default model.</param>
/// <param name="Dtype">Optional ONNX precision (<c>fp32</c> or <c>int8</c>); defaults to the configured default dtype.</param>
/// <param name="Glossary">Optional glossary entries for custom term replacement.</param>
/// <param name="EnableT2S">Optional flag to convert Traditional Chinese to Simplified Chinese before translation (defaults to <c>false</c>).</param>
internal sealed record TranslateRequestDto(
    string Text,
    string? Title = null,
    string? Model = null,
    string? Dtype = null,
    IReadOnlyList<GlossaryItemDto>? Glossary = null,
    bool? EnableT2S = null);

/// <summary>
/// Response payload for single-text translation via <c>POST /api/translate</c>.
/// </summary>
/// <param name="Model">Model identifier used for translation.</param>
/// <param name="Translation">Translated Vietnamese text.</param>
/// <param name="ElapsedMs">Elapsed translation time in milliseconds.</param>
/// <param name="Title">Translated title, if a source title was provided.</param>
internal sealed record TranslateResponseDto(
    string Model,
    string Translation,
    long ElapsedMs,
    string? Title = null);

// POST /api/translate/batch

/// <summary>
/// Request payload for translating multiple chapters together via <c>POST /api/translate/batch</c>.
/// </summary>
/// <param name="Chapters">Ordered list of chapters to translate (up to 10 per request).</param>
/// <param name="Model">Optional target model identifier.</param>
/// <param name="Dtype">Optional ONNX precision (<c>fp32</c> or <c>int8</c>).</param>
/// <param name="Glossary">Optional glossary entries applied across all chapters.</param>
/// <param name="EnableT2S">Optional flag to convert Traditional Chinese to Simplified Chinese before translation (defaults to <c>false</c>).</param>
internal sealed record BatchTranslateRequestDto(
    IReadOnlyList<ChapterRequestDto> Chapters,
    string? Model = null,
    string? Dtype = null,
    IReadOnlyList<GlossaryItemDto>? Glossary = null,
    bool? EnableT2S = null);

/// <summary>
/// Response payload for <c>POST /api/translate/batch</c>.
/// </summary>
/// <param name="Model">Model identifier used for translation.</param>
/// <param name="Chapters">Ordered list of translated chapter results.</param>
/// <param name="ElapsedMs">Total elapsed translation time in milliseconds.</param>
internal sealed record BatchTranslateResponseDto(
    string Model,
    IReadOnlyList<ChapterResponseDto> Chapters,
    long ElapsedMs);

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
/// <param name="Id">Caller-supplied chapter identifier echoed back in the response.</param>
/// <param name="Title">Translated chapter title, if a source title was provided.</param>
/// <param name="Translation">Translated chapter body text.</param>
internal sealed record ChapterResponseDto(
    string Id,
    string? Title,
    string Translation);
