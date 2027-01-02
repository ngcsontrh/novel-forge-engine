namespace NovelForgeEngine.AI;

/// <summary>
/// Represents a supported translation language pair using ISO 639-1 codes.
/// </summary>
/// <param name="Source">Source language code (e.g. <c>zh</c>).</param>
/// <param name="Target">Target language code (e.g. <c>vi</c>).</param>
public sealed record LanguagePair(string Source, string Target);

/// <summary>
/// Canonical model architecture identifiers used to select an <c>ITranslatorProvider</c> backend.
/// </summary>
public static class ModelArchitectures
{
    /// <summary>
    /// Standard Optimum-exported MarianMT ONNX layout (3 graphs: encoder, decoder, decoder_with_past).
    /// </summary>
    public const string MarianOptimum = "marian-optimum";

    /// <summary>
    /// Hachimi2 incremental 2-graph ONNX layout (encoder + decoder with fused cross_kv/past_kv and parent gathering).
    /// </summary>
    public const string Hachimi2 = "hachimi2";
}

/// <summary>
/// Describes a registered ONNX translation model and its candidate directories on disk.
/// </summary>
/// <param name="Id">Unique model identifier used in API requests (e.g. <c>hachimi60</c>).</param>
/// <param name="Name">Human-readable display name.</param>
/// <param name="Directory">Primary path to the folder containing ONNX and tokenizer files.</param>
/// <param name="FallbackDirectories">Optional fallback paths searched in order when <paramref name="Directory"/> does not contain a complete model.</param>
/// <param name="SupportedPairs">Optional language pairs supported by this model.</param>
/// <param name="Architecture">Model architecture identifier (defaults to <see cref="ModelArchitectures.MarianOptimum"/>).</param>
public sealed record ModelDefinition(
    string Id,
    string Name,
    string Directory,
    IReadOnlyList<string>? FallbackDirectories = null,
    IReadOnlyList<LanguagePair>? SupportedPairs = null,
    string Architecture = ModelArchitectures.MarianOptimum);

/// <summary>
/// Represents the runtime availability and load state of a registered model.
/// </summary>
/// <param name="Id">Unique model identifier.</param>
/// <param name="Name">Human-readable display name.</param>
/// <param name="Available"><c>true</c> if all required ONNX and tokenizer files exist on disk.</param>
/// <param name="Loaded"><c>true</c> if the model's ONNX sessions are currently loaded in memory.</param>
/// <param name="SupportedPairs">Language pairs supported by this model.</param>
public sealed record ModelStatus(
    string Id,
    string Name,
    bool Available,
    bool Loaded,
    IReadOnlyList<LanguagePair> SupportedPairs);
