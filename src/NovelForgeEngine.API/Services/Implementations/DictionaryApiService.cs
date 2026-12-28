using NovelForgeEngine.AI;
using NovelForgeEngine.API.Dtos;

namespace NovelForgeEngine.API.Services;

/// <inheritdoc cref="IDictionaryApiService" />
internal sealed class DictionaryApiService(IDictionaryService dictionaryService) : IDictionaryApiService
{
    /// <inheritdoc />
    public DictionaryStatusResponseDto GetStatus()
    {
        var status = dictionaryService.GetStatus();
        return new DictionaryStatusResponseDto(status.Available, status.EntryCount, status.Files);
    }
}
