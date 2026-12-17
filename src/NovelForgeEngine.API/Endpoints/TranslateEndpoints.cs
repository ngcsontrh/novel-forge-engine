using NovelForgeEngine.API.Dtos;
using NovelForgeEngine.API.Services;

namespace NovelForgeEngine.API.Endpoints;

/// <summary>
/// Endpoint mappings for translation routes (<c>/api/translate</c>).
/// </summary>
internal static class TranslateEndpoints
{
    /// <summary>
    /// Maps single-text and multi-chapter batch translation endpoints.
    /// </summary>
    public static RouteGroupBuilder MapTranslateEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/translate")
            .WithTags("Translate");

        group.MapPost("/", (TranslateRequestDto request, ITranslateApiService service, CancellationToken ct) =>
            service.TranslateAsync(request, ct))
            .WithName("TranslateText")
            .WithSummary("Translate a single text block (Chinese -> Vietnamese)")
            .WithDescription(
                "Translates a single Chinese text payload into Vietnamese using the requested (or default) " +
                "ONNX model and dtype, with optional glossary term overrides. Decoding hyperparameters are managed internally.")
            .Produces<TranslateResponseDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status413PayloadTooLarge)
            .Produces<ApiError>(StatusCodes.Status422UnprocessableEntity)
            .Produces<ApiError>(StatusCodes.Status503ServiceUnavailable);

        group.MapPost("/batch", (BatchTranslateRequestDto request, ITranslateApiService service, CancellationToken ct) =>
            service.TranslateBatchAsync(request, ct))
            .WithName("TranslateBatch")
            .WithSummary("Batch-translate multiple chapters (Chinese -> Vietnamese)")
            .WithDescription(
                "Translates up to 200 chapters (optional titles and bodies) in a single request, pooling chunks " +
                "across chapters for optimal CPU throughput. Decoding hyperparameters are managed internally.")
            .Produces<BatchTranslateResponseDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status413PayloadTooLarge)
            .Produces<ApiError>(StatusCodes.Status422UnprocessableEntity)
            .Produces<ApiError>(StatusCodes.Status503ServiceUnavailable);

        return group;
    }
}
