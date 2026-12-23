namespace NovelForgeEngine.AI;

/// <summary>
/// Configuration options for an <see cref="OnnxMarianTranslator"/> instance.
/// </summary>
internal sealed record TranslationOptions
{
    /// <summary>
    /// Path to the directory containing the ONNX model and tokenizer assets.
    /// </summary>
    public required string ModelDirectory { get; init; }

    /// <summary>
    /// Number of intra-op CPU threads for ONNX Runtime (<c>0</c> uses the runtime default).
    /// </summary>
    public int IntraOpNumThreads { get; init; }

    /// <summary>
    /// Beam search width (<c>1</c> enables greedy decoding).
    /// </summary>
    public int NumBeams { get; init; } = 4;

    /// <summary>
    /// Maximum number of tokens generated per chunk.
    /// </summary>
    public int MaxNewTokens { get; init; } = 512;

    /// <summary>
    /// Number of text chunks processed together per inference batch.
    /// </summary>
    public int BatchSize { get; init; } = 4;

    /// <summary>
    /// Exponential length penalty applied during beam search scoring.
    /// </summary>
    public float LengthPenalty { get; init; } = 1.0f;

    /// <summary>
    /// Enables Traditional-to-Simplified Chinese conversion (<c>OpenCC t2s</c>) before tokenization.
    /// </summary>
    public bool EnableT2S { get; init; } = true;

    /// <summary>
    /// Enables dialogue quote normalization, balancing, and spacing post-processing.
    /// </summary>
    public bool EnablePostProcessing { get; init; } = true;

    /// <summary>
    /// Execution provider and hardware accelerator configuration.
    /// </summary>
    public ExecutionProviderOptions ExecutionProvider { get; init; } = new();
}

/// <summary>
/// Optional per-request decoding overrides for a translation call.
/// </summary>
/// <param name="MaxNewTokens">Override for maximum generated tokens per chunk.</param>
/// <param name="NumBeams">Override for beam search width.</param>
/// <param name="BatchSize">Override for chunks per inference batch.</param>
public sealed record TranslationRequestOptions(
    int? MaxNewTokens = null,
    int? NumBeams = null,
    int? BatchSize = null);

/// <summary>
/// Root options used when registering NovelForgeEngine.AI services via dependency injection.
/// </summary>
public sealed class NovelForgeAIServiceOptions
{
    /// <summary>
    /// Registered translation models available to the engine.
    /// </summary>
    public List<ModelDefinition> Models { get; } = [];

    /// <summary>
    /// Default model identifier used when a request does not specify one.
    /// </summary>
    public string? DefaultModelId { get; set; }

    /// <summary>
    /// Number of intra-op CPU threads for ONNX Runtime (<c>0</c> = auto).
    /// </summary>
    public int IntraOpThreads { get; set; }

    /// <summary>
    /// Default number of chunks processed per batch.
    /// </summary>
    public int DefaultBatchSize { get; set; } = 4;

    /// <summary>
    /// Default beam search width.
    /// </summary>
    public int DefaultNumBeams { get; set; } = 4;

    /// <summary>
    /// Default maximum generated tokens per chunk.
    /// </summary>
    public int DefaultMaxNewTokens { get; set; } = 512;

    /// <summary>
    /// Maximum number of concurrent translation operations allowed at once.
    /// </summary>
    public int MaxConcurrentInferences { get; set; } = 1;

    /// <summary>
    /// Execution provider and hardware accelerator configuration.
    /// </summary>
    public ExecutionProviderOptions ExecutionProvider { get; set; } = new();

    /// <summary>
    /// Candidate directories searched in order for external <c>names*.txt</c> proper-noun dictionary files.
    /// </summary>
    public List<string> DictionaryDirectories { get; } = [];
}
