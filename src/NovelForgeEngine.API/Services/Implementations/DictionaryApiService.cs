using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using NovelForgeEngine.AI;
using NovelForgeEngine.API.Dtos;

namespace NovelForgeEngine.API.Services;

/// <inheritdoc cref="IDictionaryApiService" />
internal sealed class DictionaryApiService(IDictionaryService dictionaryService) : IDictionaryApiService
{
    private const int MaxTextBytes = 20 * 1024 * 1024;
    private const int MaxBatchItems = 100;
    private const int MaxItemChars = 50_000;
    private const string DefaultCategory = "character";

    /// <inheritdoc />
    public DictionaryStatusResponseDto GetStatus()
    {
        var status = dictionaryService.GetStatus();
        return new DictionaryStatusResponseDto(status.Available, status.EntryCount, status.Files);
    }

    /// <inheritdoc />
    public Results<Ok<ExtractDictionaryResponseDto>, UnprocessableEntity<ApiError>, StatusCodeHttpResult> Extract(
        ExtractDictionaryRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
            return TypedResults.UnprocessableEntity(new ApiError("Text must not be empty."));

        long byteCount = Encoding.UTF8.GetByteCount(request.Text);
        if (byteCount > MaxTextBytes)
            return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);

        var matches = dictionaryService.ExtractMatches(request.Text);
        var entries = MapEntries(matches);

        return TypedResults.Ok(new ExtractDictionaryResponseDto(entries, entries.Count));
    }

    /// <inheritdoc />
    public Results<Ok<BatchExtractDictionaryResponseDto>, UnprocessableEntity<ApiError>, StatusCodeHttpResult> ExtractBatch(
        BatchExtractDictionaryRequestDto request)
    {
        if (request.Items is null || request.Items.Count == 0)
            return TypedResults.UnprocessableEntity(new ApiError("Items list must not be empty."));

        if (request.Items.Count > MaxBatchItems)
            return TypedResults.UnprocessableEntity(new ApiError($"Batch exceeds maximum of {MaxBatchItems} items."));

        long totalBytes = 0;
        foreach (var item in request.Items)
        {
            if (string.IsNullOrWhiteSpace(item.Id))
                return TypedResults.UnprocessableEntity(new ApiError("Each item must have a non-empty id."));

            if (string.IsNullOrWhiteSpace(item.Text))
                return TypedResults.UnprocessableEntity(new ApiError($"Item '{item.Id}' text must not be empty."));

            if (item.Text.Length > MaxItemChars)
                return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);

            totalBytes += Encoding.UTF8.GetByteCount(item.Text);
            if (totalBytes > MaxTextBytes)
                return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var results = new List<BatchExtractDictionaryResultDto>(request.Items.Count);
        var uniqueEntries = new List<GlossaryItemDto>();
        var seenSources = new HashSet<string>(StringComparer.Ordinal);

        foreach (var item in request.Items)
        {
            var matches = dictionaryService.ExtractMatches(item.Text);
            var entries = MapEntries(matches);
            results.Add(new BatchExtractDictionaryResultDto(item.Id, entries, entries.Count));

            foreach (var entry in entries)
            {
                if (seenSources.Add(entry.Source))
                    uniqueEntries.Add(entry);
            }
        }

        return TypedResults.Ok(new BatchExtractDictionaryResponseDto(results, uniqueEntries));
    }

    private static List<GlossaryItemDto> MapEntries(IReadOnlyList<GlossaryEntry> matches)
    {
        var entries = new List<GlossaryItemDto>(matches.Count);
        foreach (var match in matches)
        {
            entries.Add(new GlossaryItemDto(match.Source, match.Target, DefaultCategory, match.Enabled));
        }

        return entries;
    }
}
