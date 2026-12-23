using Microsoft.AspNetCore.Http.HttpResults;
using NovelForgeEngine.API.Dtos;

namespace NovelForgeEngine.API.Services;

/// <summary>
/// Handles validation, DTO mapping, and orchestration for dictionary HTTP endpoints.
/// </summary>
internal interface IDictionaryApiService
{
    /// <summary>
    /// Returns the current status of the external dictionary directory.
    /// </summary>
    DictionaryStatusResponseDto GetStatus();

    /// <summary>
    /// Validates the text payload and extracts matching dictionary entries.
    /// </summary>
    Results<Ok<ExtractDictionaryResponseDto>, UnprocessableEntity<ApiError>, StatusCodeHttpResult> Extract(
        ExtractDictionaryRequestDto request);

    /// <summary>
    /// Validates a batch of text items and extracts matching dictionary entries for each item
    /// along with a merged deduplicated list across the batch.
    /// </summary>
    Results<Ok<BatchExtractDictionaryResponseDto>, UnprocessableEntity<ApiError>, StatusCodeHttpResult> ExtractBatch(
        BatchExtractDictionaryRequestDto request);
}
