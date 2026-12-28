using NovelForgeEngine.API.Dtos;

namespace NovelForgeEngine.API.Services;

/// <summary>
/// Handles DTO mapping for dictionary status HTTP endpoints.
/// </summary>
internal interface IDictionaryApiService
{
    /// <summary>
    /// Returns the current status of the external dictionary directory.
    /// </summary>
    DictionaryStatusResponseDto GetStatus();
}
