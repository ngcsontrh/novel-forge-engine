using NovelForgeEngine.API.Dtos;
using NovelForgeEngine.API.Services;

namespace NovelForgeEngine.API.Endpoints;

/// <summary>
/// Endpoint mappings for external dictionary routes (<c>/api/dictionary</c>).
/// </summary>
internal static class DictionaryEndpoints
{
    /// <summary>
    /// Maps the <c>GET /api/dictionary</c> status endpoint.
    /// </summary>
    public static RouteGroupBuilder MapDictionaryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/dictionary")
            .WithTags("Dictionary");

        group.MapGet("/", (IDictionaryApiService service) => TypedResults.Ok(service.GetStatus()))
            .WithName("GetDictionaryStatus")
            .WithSummary("Check external dictionary availability and loaded files")
            .WithDescription(
                "Scans the configured dictionary directory for names*.txt files (case-insensitive, source=target format) " +
                "and returns availability, total unique entry count, and loaded file names.")
            .Produces<DictionaryStatusResponseDto>(StatusCodes.Status200OK);

        return group;
    }
}
