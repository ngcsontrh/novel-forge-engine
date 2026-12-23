namespace NovelForgeEngine.AI;

/// <summary>
/// Supported cross-platform ONNX Runtime execution provider selections backed by official NuGet packages.
/// </summary>
public enum ExecutionProviderKind
{
    /// <summary>
    /// Automatically selects the best available accelerator in the current build and falls back to CPU.
    /// </summary>
    Auto = 0,

    /// <summary>
    /// Forces execution on the CPU execution provider.
    /// </summary>
    Cpu,

    /// <summary>
    /// Uses NVIDIA CUDA execution provider (<c>Microsoft.ML.OnnxRuntime.Gpu.*</c>).
    /// </summary>
    Cuda,

    /// <summary>
    /// Uses NVIDIA TensorRT execution provider (<c>Microsoft.ML.OnnxRuntime.Gpu.*</c>) with best-effort CUDA fallback.
    /// </summary>
    Tensorrt,

    /// <summary>
    /// Uses the cross-vendor native WebGPU plugin execution provider (<c>Microsoft.ML.OnnxRuntime.EP.WebGpu</c>, Vulkan/D3D12/Metal).
    /// </summary>
    WebGpu,

    /// <summary>
    /// Uses Intel OpenVINO execution provider (<c>Intel.ML.OnnxRuntime.EP.OpenVINO</c>) for Intel CPU, GPU, and NPU.
    /// </summary>
    OpenVino,
}

/// <summary>
/// Configuration options controlling which ONNX Runtime execution provider and device are used.
/// </summary>
public sealed record ExecutionProviderOptions
{
    /// <summary>
    /// Requested execution provider selection (defaults to <see cref="ExecutionProviderKind.Auto"/>).
    /// </summary>
    public ExecutionProviderKind Provider { get; init; } = ExecutionProviderKind.Auto;

    /// <summary>
    /// Zero-based accelerator device index (used by CUDA, TensorRT, WebGPU, and multi-device OpenVINO).
    /// </summary>
    public int DeviceId { get; init; }

    /// <summary>
    /// Optional provider-specific target device type (for example OpenVINO <c>GPU</c>, <c>GPU.0</c>, <c>NPU</c>, <c>CPU</c>, or <c>AUTO</c>).
    /// </summary>
    public string? DeviceType { get; init; }

    /// <summary>
    /// Optional GPU arena memory limit in megabytes (used by CUDA when greater than zero).
    /// </summary>
    public long? GpuMemoryLimitMb { get; init; }

    /// <summary>
    /// Enables automatic fallback to <c>CPUExecutionProvider</c> if the requested accelerator fails to initialize.
    /// </summary>
    public bool FallbackToCpu { get; init; } = true;

    /// <summary>
    /// Optional raw key-value provider options forwarded to the selected execution provider.
    /// </summary>
    public IReadOnlyDictionary<string, string>? ProviderOptions { get; init; }
}

/// <summary>
/// Parses and formats <see cref="ExecutionProviderKind"/> values and raw provider option strings.
/// </summary>
public static class ExecutionProviderParser
{
    private const string ValidProviderNames =
        "auto (alias: gpu), cpu, cuda (alias: nvidia), tensorrt (alias: trt), " +
        "webgpu (aliases: wgpu, vulkan, amd), openvino (aliases: ov, intel)";

    /// <summary>
    /// Attempts to parse an execution provider name or alias, ignoring case, surrounding whitespace, hyphens, and underscores.
    /// </summary>
    /// <param name="value">The raw provider name.</param>
    /// <param name="provider">The parsed <see cref="ExecutionProviderKind"/> when successful.</param>
    /// <returns><c>true</c> if the value matched a known provider or alias; otherwise, <c>false</c>.</returns>
    public static bool TryParse(string? value, out ExecutionProviderKind provider)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            provider = default;
            return false;
        }

        string normalized = Normalize(value);
        switch (normalized)
        {
            case "auto":
            case "gpu":
                provider = ExecutionProviderKind.Auto;
                return true;
            case "cpu":
                provider = ExecutionProviderKind.Cpu;
                return true;
            case "cuda":
            case "nvidia":
                provider = ExecutionProviderKind.Cuda;
                return true;
            case "tensorrt":
            case "trt":
                provider = ExecutionProviderKind.Tensorrt;
                return true;
            case "webgpu":
            case "wgpu":
            case "vulkan":
            case "amd":
                provider = ExecutionProviderKind.WebGpu;
                return true;
            case "openvino":
            case "ov":
            case "intel":
                provider = ExecutionProviderKind.OpenVino;
                return true;
            default:
                provider = default;
                return false;
        }
    }

    /// <summary>
    /// Parses an execution provider string, returning <see cref="ExecutionProviderKind.Auto"/> for null or whitespace input.
    /// </summary>
    /// <param name="value">The raw provider name or alias.</param>
    /// <returns>The parsed <see cref="ExecutionProviderKind"/>.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="value"/> is not a recognized provider name or alias.</exception>
    public static ExecutionProviderKind ParseOrThrow(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return ExecutionProviderKind.Auto;

        if (TryParse(value, out var provider))
            return provider;

        throw new ArgumentException(
            $"Unsupported execution provider '{value}'. Valid values: {ValidProviderNames}.",
            nameof(value));
    }

    /// <summary>
    /// Returns the canonical lowercase name for the specified <see cref="ExecutionProviderKind"/>.
    /// </summary>
    /// <param name="provider">The execution provider value.</param>
    /// <returns>The canonical lowercase name.</returns>
    public static string ToCanonicalName(ExecutionProviderKind provider) => provider switch
    {
        ExecutionProviderKind.Auto => "auto",
        ExecutionProviderKind.Cpu => "cpu",
        ExecutionProviderKind.Cuda => "cuda",
        ExecutionProviderKind.Tensorrt => "tensorrt",
        ExecutionProviderKind.WebGpu => "webgpu",
        ExecutionProviderKind.OpenVino => "openvino",
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, "Unknown execution provider kind."),
    };

    /// <summary>
    /// Parses a semicolon-delimited <c>key=value;key2=value2</c> string into a dictionary of provider options.
    /// </summary>
    /// <param name="rawOptions">Raw provider options string.</param>
    /// <returns>A dictionary of parsed options, or <c>null</c> when <paramref name="rawOptions"/> is null or whitespace.</returns>
    /// <exception cref="FormatException">Thrown when any non-empty entry lacks <c>=</c> or has an empty key.</exception>
    public static IReadOnlyDictionary<string, string>? ParseProviderOptions(string? rawOptions)
    {
        if (string.IsNullOrWhiteSpace(rawOptions))
            return null;

        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        string[] entries = rawOptions.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (string entry in entries)
        {
            int sep = entry.IndexOf('=', StringComparison.Ordinal);
            if (sep <= 0)
            {
                throw new FormatException(
                    $"Invalid execution provider option entry '{entry}'. Expected 'key=value' separated by ';'.");
            }

            string key = entry[..sep].Trim();
            string value = entry[(sep + 1)..].Trim();
            if (key.Length == 0)
            {
                throw new FormatException(
                    $"Invalid execution provider option entry '{entry}'. Option key must not be empty.");
            }

            result[key] = value;
        }

        return result.Count > 0 ? result : null;
    }

    private static string Normalize(string value)
    {
        ReadOnlySpan<char> trimmed = value.AsSpan().Trim();
        Span<char> buffer = trimmed.Length <= 64
            ? stackalloc char[trimmed.Length]
            : new char[trimmed.Length];

        int len = 0;
        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            if (c is '-' or '_')
                continue;

            buffer[len++] = char.ToLowerInvariant(c);
        }

        return new string(buffer[..len]);
    }
}
