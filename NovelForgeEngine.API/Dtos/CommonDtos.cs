namespace NovelForgeEngine.API.Dtos;

/// <summary>
/// Standard error payload returned by API endpoints for validation or runtime errors.
/// </summary>
/// <param name="Detail">Human-readable description of the error.</param>
internal sealed record ApiError(string Detail);

/// <summary>
/// Represents a glossary term mapping supplied in translation API requests.
/// </summary>
/// <param name="Source">Source-language term to match.</param>
/// <param name="Target">Target-language replacement text.</param>
/// <param name="Category">Optional term category label (e.g. <c>term</c>, <c>character</c>).</param>
/// <param name="Enabled">Whether this entry is active during translation.</param>
internal sealed record GlossaryItemDto(
    string Source,
    string Target,
    string Category = "term",
    bool Enabled = true);
