namespace NovelForgeEngine.AI;

/// <summary>
/// Manages configured ONNX translation models, handling lazy loading, caching, and resource disposal.
/// </summary>
public interface ITranslatorManager : IDisposable
{
    /// <summary>
    /// Gets the identifier of the default translation model.
    /// </summary>
    string DefaultModelId { get; }

    /// <summary>
    /// Gets the list of model identifiers currently loaded into memory.
    /// </summary>
    IReadOnlyList<string> LoadedModels { get; }

    /// <summary>
    /// Gets the configured execution provider options used when loading models.
    /// </summary>
    ExecutionProviderOptions ExecutionProviderOptions { get; }

    /// <summary>
    /// Gets the execution providers discoverable in the current runtime environment.
    /// </summary>
    IReadOnlyList<string> AvailableExecutionProviders { get; }

    /// <summary>
    /// Determines whether a model with the specified identifier is registered.
    /// </summary>
    /// <param name="modelId">The model identifier to check.</param>
    /// <returns><c>true</c> if the model is registered; otherwise, <c>false</c>.</returns>
    bool HasModel(string modelId);

    /// <summary>
    /// Checks live on disk whether all required ONNX and tokenizer files exist for the specified model.
    /// </summary>
    /// <param name="modelId">The target model identifier, or <c>null</c> to check <see cref="DefaultModelId"/>.</param>
    /// <returns><c>true</c> if the model is registered and all required files exist on disk; otherwise, <c>false</c>.</returns>
    bool IsModelAvailable(string? modelId = null);

    /// <summary>
    /// Returns the availability and load status of all registered models.
    /// </summary>
    IReadOnlyList<ModelStatus> GetModels();

    /// <summary>
    /// Ensures the specified model is loaded into memory, loading it lazily if needed.
    /// </summary>
    /// <param name="modelId">The target model identifier, or <c>null</c> to use <see cref="DefaultModelId"/>.</param>
    void Preload(string? modelId = null);
}
