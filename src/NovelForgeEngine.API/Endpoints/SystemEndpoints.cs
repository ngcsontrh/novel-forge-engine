using NovelForgeEngine.API.Dtos;
using NovelForgeEngine.API.Services;

namespace NovelForgeEngine.API.Endpoints;

/// <summary>
/// Endpoint mappings for system health and model inspection routes (<c>/api</c>).
/// </summary>
internal static class SystemEndpoints
{
    /// <summary>
    /// Maps <c>GET /api/health</c> and <c>GET /api/models</c> endpoints.
    /// </summary>
    public static RouteGroupBuilder MapSystemEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api")
            .WithTags("System");

        group.MapGet("/health", (ISystemApiService service) => TypedResults.Ok(service.GetHealth()))
            .WithName("GetHealth")
            .WithSummary("Check service health and live model availability")
            .WithDescription(
                "Returns service health status, configured default model/dtype, configured and discoverable ONNX Runtime execution providers, " +
                "models currently loaded in memory, and the live list of models currently available on disk in the configured models directory.")
            .Produces<HealthResponse>(StatusCodes.Status200OK);

        group.MapGet("/models", (ISystemApiService service) => TypedResults.Ok(service.GetModels()))
            .WithName("GetModels")
            .WithSummary("List available ONNX models")
            .WithDescription(
                "Scans the configured models directory live on disk and returns only the model variants " +
                "whose required ONNX and tokenizer files are present, along with their active execution provider when loaded.")
            .Produces<ModelsResponse>(StatusCodes.Status200OK);

        return group;
    }
}
