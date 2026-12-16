namespace NovelForgeEngine.AI;

/// <summary>
/// Describes a registered ONNX translation model and its directory on disk.
/// </summary>
/// <param name="Id">Unique model identifier used in API requests (e.g. <c>hachimi60</c>).</param>
/// <param name="Name">Human-readable display name.</param>
/// <param name="Directory">Absolute path to the folder containing ONNX and tokenizer files.</param>
public sealed record ModelDefinition(
    string Id,
    string Name,
    string Directory);

/// <summary>
/// Represents the runtime availability and load state of a registered model.
/// </summary>
/// <param name="Id">Unique model identifier.</param>
/// <param name="Name">Human-readable display name.</param>
/// <param name="Available"><c>true</c> if the model directory exists on disk.</param>
/// <param name="Loaded"><c>true</c> if the model's ONNX sessions are currently loaded in memory.</param>
public sealed record ModelStatus(
    string Id,
    string Name,
    bool Available,
    bool Loaded);
