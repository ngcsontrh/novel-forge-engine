using NovelForgeEngine.API.Dtos;
using NovelForgeEngine.API.Services;

namespace NovelForgeEngine.API.Endpoints;

/// <summary>
/// Endpoint mappings for external dictionary routes (<c>/api/dictionary</c>).
/// </summary>
internal static class DictionaryEndpoints
{
    /// <summary>
    /// Maps <c>GET /api/dictionary</c> and <c>POST /api/dictionary/extract</c> endpoints.
    /// </summary>
    public static RouteGroupBuilder MapDictionaryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/dictionary")
            .WithTags("Dictionary");

        group.MapGet("/", (IDictionaryApiService service) => TypedResults.Ok(service.GetStatus()))
            .WithName("GetDictionaryStatus")
            .WithSummary("Check external dictionary availability and loaded files")
            .WithDescription(
                "Scans the configured dictionary directory for names*.txt files (source=target format) " +
                "and returns availability, total unique entry count, and loaded file names.")
            .Produces<DictionaryStatusResponseDto>(StatusCodes.Status200OK);

        group.MapPost("/extract", (ExtractDictionaryRequestDto request, IDictionaryApiService service) =>
            service.Extract(request))
            .WithName("ExtractDictionaryEntries")
            .WithSummary("Extract matching proper-noun dictionary entries from text")
            .WithDescription(
                "Scans the supplied text against all loaded external dictionary " +
                "files using longest-match-first matching, returning deduplicated glossary entries in order of first appearance.")
            .Produces<ExtractDictionaryResponseDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status413PayloadTooLarge)
            .Produces<ApiError>(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/extract/batch", (BatchExtractDictionaryRequestDto request, IDictionaryApiService service) =>
            service.ExtractBatch(request))
            .WithName("ExtractDictionaryEntriesBatch")
            .WithSummary("Batch-extract matching proper-noun dictionary entries from multiple texts")
            .WithDescription(
                "Scans up to 100 text items (up to 50,000 characters per item, 20 MB total UTF-8) against all loaded " +
                "external names*.txt dictionary files with Traditional-to-Simplified normalization, returning per-item " +
                "matches and a merged deduplicated list across the batch.")
            .Produces<BatchExtractDictionaryResponseDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status413PayloadTooLarge)
            .Produces<ApiError>(StatusCodes.Status422UnprocessableEntity);

        return group;
    }
}
