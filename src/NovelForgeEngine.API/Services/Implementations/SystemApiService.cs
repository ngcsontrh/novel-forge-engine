using NovelForgeEngine.AI;
using NovelForgeEngine.API.Dtos;

namespace NovelForgeEngine.API.Services;

/// <inheritdoc cref="ISystemApiService" />
internal sealed class SystemApiService(ITranslatorManager manager) : ISystemApiService
{
    /// <inheritdoc />
    public HealthResponse GetHealth() =>
        new(true, manager.LoadedModels);

    /// <inheritdoc />
    public ModelsResponse GetModels()
    {
        var items = manager.GetModels()
            .Select(m => new ModelInfoDto(m.Id, m.Name, m.Available, m.Loaded))
            .ToList();
        return new ModelsResponse(items);
    }
}
