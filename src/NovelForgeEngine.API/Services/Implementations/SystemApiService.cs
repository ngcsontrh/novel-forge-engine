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
                var pairs = m.SupportedPairs
                    .Select(p => new LanguagePairDto(p.Source, p.Target))
                    .ToList();
                return new ModelInfoDto(id, dtype, m.Name, m.Available, m.Loaded, pairs);
            })
            .ToList();
}
