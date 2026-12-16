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
            .WithName("Health");

        group.MapGet("/models", (ISystemApiService service) => TypedResults.Ok(service.GetModels()))
            .WithName("GetModels");

        return group;
    }
}
