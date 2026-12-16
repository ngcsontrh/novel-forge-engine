namespace NovelForgeEngine.API.Dtos;

// GET /api/health

/// <summary>
/// Response payload for the <c>GET /api/health</c> endpoint.
/// </summary>
/// <param name="Ok"><c>true</c> when the service is healthy and accepting requests.</param>
/// <param name="InferenceLoadedModels">Identifiers of ONNX models currently loaded in memory.</param>
internal sealed record HealthResponse(
    bool Ok,
    IReadOnlyList<string> InferenceLoadedModels);

// GET /api/models

/// <summary>
/// Response payload for the <c>GET /api/models</c> endpoint.
/// </summary>
/// <param name="Models">List of configured translation models and their statuses.</param>
internal sealed record ModelsResponse(IReadOnlyList<ModelInfoDto> Models);

/// <summary>
/// Status details for an individual configured translation model.
/// </summary>
/// <param name="Id">Unique model identifier.</param>
/// <param name="Name">Human-readable model name.</param>
/// <param name="Available"><c>true</c> if the model directory exists on disk.</param>
/// <param name="Loaded"><c>true</c> if the model is currently loaded in memory.</param>
internal sealed record ModelInfoDto(
    string Id,
    string Name,
    bool Available,
    bool Loaded);
