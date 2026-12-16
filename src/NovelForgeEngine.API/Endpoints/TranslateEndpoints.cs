using NovelForgeEngine.API.Dtos;
using NovelForgeEngine.API.Services;

namespace NovelForgeEngine.API.Endpoints;

/// <summary>
/// Endpoint mappings for translation routes (<c>/api/translate</c>).
/// </summary>
internal static class TranslateEndpoints
{
    /// <summary>
    /// Maps single-text, file-upload, and multi-chapter batch translation endpoints.
    /// </summary>
    public static RouteGroupBuilder MapTranslateEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/translate")
            .WithTags("Translate");

        group.MapPost("/", (TranslateRequestDto request, ITranslateApiService service, CancellationToken ct) =>
            service.TranslateAsync(request, ct))
            .WithName("Translate");

        group.MapPost("/file", (HttpRequest httpRequest, ITranslateApiService service, CancellationToken ct) =>
            service.TranslateFileAsync(httpRequest, ct))
            .DisableAntiforgery()
            .WithName("TranslateFile");

        group.MapPost("/batch", (BatchTranslateRequestDto request, ITranslateApiService service, CancellationToken ct) =>
            service.TranslateBatchAsync(request, ct))
            .WithName("TranslateBatch");

        return group;
    }
}
