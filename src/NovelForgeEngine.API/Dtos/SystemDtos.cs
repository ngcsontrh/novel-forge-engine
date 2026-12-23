namespace NovelForgeEngine.API.Dtos;

// GET /api/health

/// <summary>
/// Response payload for the <c>GET /api/health</c> endpoint.
/// </summary>
/// <param name="Ok"><c>true</c> when the service is healthy and accepting requests.</param>
/// <param name="DefaultModel">Configured default model identifier.</param>
/// <param name="DefaultDtype">Configured default ONNX precision/quantization.</param>
/// <param name="ConfiguredExecutionProvider">Configured execution provider selection (e.g. <c>auto</c>, <c>cpu</c>, <c>cuda</c>, <c>webgpu</c>).</param>
/// <param name="GpuDeviceId">Configured zero-based GPU/accelerator device index.</param>
/// <param name="AvailableExecutionProviders">ONNX Runtime execution providers discoverable in the current environment.</param>
/// <param name="InferenceLoadedModels">Canonical identifiers of ONNX models currently loaded in memory.</param>
/// <param name="Models">Models currently available on disk in the configured models directory.</param>
internal sealed record HealthResponse(
    bool Ok,
    string DefaultModel,
    string DefaultDtype,
    string ConfiguredExecutionProvider,
    int GpuDeviceId,
    IReadOnlyList<string> AvailableExecutionProviders,
    IReadOnlyList<string> InferenceLoadedModels,
    IReadOnlyList<ModelInfoDto> Models);

// GET /api/models

/// <summary>
/// Response payload for the <c>GET /api/models</c> endpoint.
/// </summary>
/// <param name="Models">List of models currently available in the configured models directory.</param>
internal sealed record ModelsResponse(IReadOnlyList<ModelInfoDto> Models);

/// <summary>
/// Supported translation language pair for a model.
/// </summary>
/// <param name="Source">ISO 639-1 source language code (e.g. <c>zh</c>).</param>
/// <param name="Target">ISO 639-1 target language code (e.g. <c>vi</c>).</param>
internal sealed record LanguagePairDto(string Source, string Target);

/// <summary>
/// Status details for an available translation model variant.
/// </summary>
/// <param name="Id">Model identifier (e.g. <c>hachimi60</c>).</param>
/// <param name="Dtype">ONNX precision/quantization (e.g. <c>int8</c> or <c>fp32</c>).</param>
/// <param name="Name">Human-readable model name.</param>
/// <param name="Available"><c>true</c> if all required ONNX and tokenizer files exist on disk.</param>
/// <param name="Loaded"><c>true</c> if the model is currently loaded in memory.</param>
/// <param name="SupportedPairs">Language pairs supported by this model.</param>
/// <param name="ExecutionProvider">Active ONNX Runtime execution provider name when loaded, or <c>null</c> otherwise.</param>
internal sealed record ModelInfoDto(
    string Id,
    string Dtype,
    string Name,
    bool Available,
    bool Loaded,
    IReadOnlyList<LanguagePairDto> SupportedPairs,
    string? ExecutionProvider = null);
