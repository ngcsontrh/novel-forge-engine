namespace NovelForgeEngine.Cli.Configuration;

/// <summary>
/// Holds the resolved writable root directory where downloaded ONNX model variants are stored.
/// </summary>
/// <param name="ModelsRoot">Absolute root directory containing model variant subdirectories.</param>
internal sealed record ModelStorageOptions(string ModelsRoot);
