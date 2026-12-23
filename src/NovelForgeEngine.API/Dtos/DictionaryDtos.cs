namespace NovelForgeEngine.API.Dtos;

// GET /api/dictionary

/// <summary>
/// Response payload describing the current external dictionary directory state via <c>GET /api/dictionary</c>.
/// </summary>
/// <param name="Available"><c>true</c> if a dictionary folder was found on disk.</param>
/// <param name="EntryCount">Total number of unique <c>source=target</c> entries currently loaded.</param>
/// <param name="Files">Ordered list of loaded <c>names*.txt</c> dictionary file names.</param>
internal sealed record DictionaryStatusResponseDto(
    bool Available,
    int EntryCount,
    IReadOnlyList<string> Files);

// POST /api/dictionary/extract

/// <summary>
/// Request payload for extracting matching proper-noun dictionary entries from a chapter via
/// <c>POST /api/dictionary/extract</c>.
/// </summary>
/// <param name="Text">Text to scan for matching dictionary entries.</param>
internal sealed record ExtractDictionaryRequestDto(string Text);

/// <summary>
/// Response payload containing dictionary entries found in the supplied chapter text.
/// </summary>
/// <param name="Entries">Matched dictionary entries in order of first appearance, compatible with translation glossary input.</param>
/// <param name="Count">Total number of matched entries.</param>
internal sealed record ExtractDictionaryResponseDto(
    IReadOnlyList<GlossaryItemDto> Entries,
    int Count);

// POST /api/dictionary/extract/batch

/// <summary>
/// Individual text item within a batch dictionary extraction request.
/// </summary>
/// <param name="Id">Caller-supplied identifier echoed back in the corresponding result.</param>
/// <param name="Text">Text to scan for matching dictionary entries (up to 50,000 characters per item).</param>
internal sealed record BatchExtractDictionaryItemDto(
    string Id,
    string Text);

/// <summary>
/// Request payload for extracting matching proper-noun dictionary entries from multiple texts
/// via <c>POST /api/dictionary/extract/batch</c>.
/// </summary>
/// <param name="Items">Ordered list of text items to scan (up to 100 items, 20 MB total UTF-8).</param>
internal sealed record BatchExtractDictionaryRequestDto(
    IReadOnlyList<BatchExtractDictionaryItemDto> Items);

/// <summary>
/// Per-item extraction result within a batch dictionary extraction response.
/// </summary>
/// <param name="Id">Caller-supplied identifier echoed back from the request.</param>
/// <param name="Entries">Matched dictionary entries found in this item, in order of first appearance.</param>
/// <param name="Count">Number of matched entries found in this item.</param>
internal sealed record BatchExtractDictionaryResultDto(
    string Id,
    IReadOnlyList<GlossaryItemDto> Entries,
    int Count);

/// <summary>
/// Response payload for <c>POST /api/dictionary/extract/batch</c>.
/// </summary>
/// <param name="Results">Per-item extraction results preserving request order.</param>
/// <param name="UniqueEntries">Merged deduplicated entries across all items, in order of first appearance.</param>
internal sealed record BatchExtractDictionaryResponseDto(
    IReadOnlyList<BatchExtractDictionaryResultDto> Results,
    IReadOnlyList<GlossaryItemDto> UniqueEntries);
