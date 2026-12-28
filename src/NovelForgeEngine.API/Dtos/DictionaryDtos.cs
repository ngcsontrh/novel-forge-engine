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
