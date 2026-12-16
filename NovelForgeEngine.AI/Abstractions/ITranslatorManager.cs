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
    /// Determines whether a model with the specified identifier is registered.
    /// </summary>
    /// <param name="modelId">The model identifier to check.</param>
    /// <returns><c>true</c> if the model is registered; otherwise, <c>false</c>.</returns>
    bool HasModel(string modelId);

    /// <summary>
    /// Returns the availability and load status of all registered models.
    /// </summary>
    IReadOnlyList<ModelStatus> GetModels();

    /// <summary>
    /// Retrieves a loaded translator instance for the specified model, loading it lazily if needed.
    /// </summary>
    /// <param name="modelId">The target model identifier, or <c>null</c> to use <see cref="DefaultModelId"/>.</param>
    /// <returns>The ready-to-use <see cref="OnnxMarianTranslator"/> instance.</returns>
    OnnxMarianTranslator GetOrLoad(string? modelId = null);
}
