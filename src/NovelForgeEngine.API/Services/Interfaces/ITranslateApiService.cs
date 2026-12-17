using Microsoft.AspNetCore.Http.HttpResults;
using NovelForgeEngine.API.Dtos;

namespace NovelForgeEngine.API.Services;

/// <summary>
/// Handles validation, DTO mapping, and execution for translation HTTP endpoints.
/// </summary>
internal interface ITranslateApiService
{
    /// <summary>
    /// Validates and translates a single text request.
    /// </summary>
    Task<Results<Ok<TranslateResponseDto>, UnprocessableEntity<ApiError>, StatusCodeHttpResult>> TranslateAsync(
        TranslateRequestDto request,
        CancellationToken ct);

    /// <summary>
    /// Validates and batch-translates multiple chapters in a single request.
    /// </summary>
    Task<Results<Ok<BatchTranslateResponseDto>, UnprocessableEntity<ApiError>, StatusCodeHttpResult>> TranslateBatchAsync(
        BatchTranslateRequestDto request,
        CancellationToken ct);
}
