namespace NovelForgeEngine.Cli.Configuration;

/// <summary>
/// Runtime configuration parsed from command-line arguments and environment variables.
/// </summary>
/// <param name="DefaultModel">Default model identifier (e.g. <c>hachimi60</c>).</param>
/// <param name="DefaultDtype">Default ONNX precision/quantization (e.g. <c>fp32</c> or <c>int8</c>).</param>
/// <param name="ModelsRoot">Root directory containing model variant folders (default: <c>models</c>).</param>
/// <param name="DictionaryRoot">Directory containing <c>names*.txt</c> dictionary files (default: <c>dictionary</c>).</param>
/// <param name="IntraOpThreads">ONNX intra-op thread count (<c>0</c> lets ONNX Runtime choose).</param>
/// <param name="DefaultBatchSize">Default inference batch size.</param>
/// <param name="DefaultNumBeams">Default beam search width.</param>
/// <param name="DefaultMaxNewTokens">Default maximum generated tokens per chunk.</param>
/// <param name="MaxConcurrentInferences">Maximum number of concurrent ONNX inference runs.</param>
/// <param name="PreloadDefaultModel">Whether to preload the default model in the background at startup.</param>
/// <param name="ShowHelp">Whether help usage text was requested.</param>
internal sealed record CliOptions(
    string DefaultModel = "hachimi60",
    string DefaultDtype = "fp32",
    string ModelsRoot = "models",
    string DictionaryRoot = "dictionary",
    int IntraOpThreads = 0,
    int DefaultBatchSize = 4,
    int DefaultNumBeams = 4,
    int DefaultMaxNewTokens = 512,
    int MaxConcurrentInferences = 1,
    bool PreloadDefaultModel = false,
    bool ShowHelp = false);
