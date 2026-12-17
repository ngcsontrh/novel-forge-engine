using NovelForgeEngine.AI;
using NovelForgeEngine.API.Dtos;

namespace NovelForgeEngine.API.Services;

/// <inheritdoc cref="ISystemApiService" />
internal sealed class SystemApiService(
    ITranslatorManager manager,
    ModelSelectionOptions selectionOptions) : ISystemApiService
{
    /// <inheritdoc />
    public HealthResponse GetHealth() =>
        new(
            true,
            selectionOptions.DefaultModel,
            selectionOptions.DefaultDtype,
            manager.LoadedModels,
            GetAvailableModelDtos());

    /// <inheritdoc />
    public ModelsResponse GetModels() =>
        new(GetAvailableModelDtos());

    private List<ModelInfoDto> GetAvailableModelDtos() =>
        manager.GetModels()
            .Where(m => m.Available)
            .Select(m =>
            {
                var (id, dtype) = ModelSelectionOptions.ParseKey(m.Id);
                return new ModelInfoDto(id, dtype, m.Name, m.Available, m.Loaded);
            })
            .ToList();
}
