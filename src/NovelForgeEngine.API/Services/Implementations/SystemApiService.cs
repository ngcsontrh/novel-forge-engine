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
            ExecutionProviderParser.ToCanonicalName(manager.ExecutionProviderOptions.Provider),
            manager.ExecutionProviderOptions.DeviceId,
            manager.AvailableExecutionProviders,
            manager.LoadedModels,
            GetAvailableModelDtos());

    /// <inheritdoc />
    public ModelsResponse GetModels() =>
        new(GetAvailableModelDtos());

    private List<ModelInfoDto> GetAvailableModelDtos() =>
        manager.GetModels()
            .Where(static m => m.Available)
            .Select(static m =>
            {
                var (id, dtype) = ModelSelectionOptions.ParseKey(m.Id);
                var pairs = m.SupportedPairs
                    .Select(static p => new LanguagePairDto(p.Source, p.Target))
                    .ToList();
                return new ModelInfoDto(id, dtype, m.Name, m.Available, m.Loaded, pairs, m.ExecutionProvider);
            })
            .ToList();
}
