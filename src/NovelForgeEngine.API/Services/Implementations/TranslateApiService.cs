using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using NovelForgeEngine.AI;
using NovelForgeEngine.API.Dtos;

namespace NovelForgeEngine.API.Services;

/// <inheritdoc cref="ITranslateApiService" />
internal sealed class TranslateApiService(
    ITranslationService translationService,
    IDictionaryService dictionaryService,
    ModelSelectionOptions selectionOptions) : ITranslateApiService
{
    private const int MaxTextBytes = 20 * 1024 * 1024;
    private const int MaxBatchChapters = 10;

    /// <inheritdoc />
    public async Task<Results<Ok<TranslateResponseDto>, UnprocessableEntity<ApiError>, StatusCodeHttpResult>> TranslateAsync(
        TranslateRequestDto request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
            return TypedResults.UnprocessableEntity(new ApiError("Text must not be empty."));

        long byteCount = Encoding.UTF8.GetByteCount(request.Text)
            + (request.Title is not null ? Encoding.UTF8.GetByteCount(request.Title) : 0);
        if (byteCount > MaxTextBytes)
            return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);

        var (modelName, dtype, modelKey) = selectionOptions.Resolve(request.Model, request.Dtype);
        if (!translationService.HasModel(modelKey))
            return TypedResults.UnprocessableEntity(new ApiError($"Unknown model or dtype: model='{modelName}', dtype='{dtype}'."));

        bool enableT2S = request.EnableT2S == true;
        string sourceText = enableT2S ? TraditionalToSimplifiedConverter.Convert(request.Text) : request.Text;
        string? sourceTitle = enableT2S && request.Title is not null
            ? TraditionalToSimplifiedConverter.Convert(request.Title)
            : request.Title;
        var glossaryItems = NormalizeGlossary(request.Glossary, enableT2S);
        var glossary = BuildEffectiveGlossary(glossaryItems, [sourceText, sourceTitle]);

        try
        {
            if (!string.IsNullOrWhiteSpace(sourceTitle))
            {
                var batchResult = await translationService.TranslateChaptersAsync(
                    [new ChapterInput("single", sourceText, sourceTitle)],
                    modelKey,
                    glossary,
                    null,
                    ct);
                var translated = batchResult.Chapters[0];
                return TypedResults.Ok(new TranslateResponseDto(
                    modelKey,
                    translated.Translation,
                    (long)Math.Round(batchResult.ElapsedMs),
                    translated.Title));
            }

            var result = await translationService.TranslateAsync(sourceText, modelKey, glossary, null, ct);
            return TypedResults.Ok(new TranslateResponseDto(
                modelKey,
                result.Text,
                (long)Math.Round(result.ElapsedMs)));
        }
        catch (DirectoryNotFoundException)
        {
            return TypedResults.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    /// <inheritdoc />
    public async Task<Results<Ok<BatchTranslateResponseDto>, UnprocessableEntity<ApiError>, StatusCodeHttpResult>> TranslateBatchAsync(
        BatchTranslateRequestDto request,
        CancellationToken ct)
    {
        if (request.Chapters is null || request.Chapters.Count == 0)
            return TypedResults.UnprocessableEntity(new ApiError("Chapters list must not be empty."));

        if (request.Chapters.Count > MaxBatchChapters)
            return TypedResults.UnprocessableEntity(new ApiError($"Batch exceeds maximum of {MaxBatchChapters} chapters."));

        long totalBytes = 0;
        foreach (var ch in request.Chapters)
        {
            if (string.IsNullOrWhiteSpace(ch.Text))
                return TypedResults.UnprocessableEntity(new ApiError($"Chapter '{ch.Id}' text must not be empty."));
            totalBytes += Encoding.UTF8.GetByteCount(ch.Text);
            if (totalBytes > MaxTextBytes)
                return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var (modelName, dtype, modelKey) = selectionOptions.Resolve(request.Model, request.Dtype);
        if (!translationService.HasModel(modelKey))
            return TypedResults.UnprocessableEntity(new ApiError($"Unknown model or dtype: model='{modelName}', dtype='{dtype}'."));

        bool enableT2S = request.EnableT2S == true;
        var inputs = request.Chapters
            .Select(c => new ChapterInput(
                c.Id,
                enableT2S ? TraditionalToSimplifiedConverter.Convert(c.Text) : c.Text,
                enableT2S && c.Title is not null ? TraditionalToSimplifiedConverter.Convert(c.Title) : c.Title))
            .ToList();
        var textsToScan = new List<string?>(inputs.Count * 2);
        foreach (var ch in inputs)
        {
            textsToScan.Add(ch.Text);
            if (!string.IsNullOrWhiteSpace(ch.Title))
                textsToScan.Add(ch.Title);
        }
        var glossaryItems = NormalizeGlossary(request.Glossary, enableT2S);
        var glossary = BuildEffectiveGlossary(glossaryItems, textsToScan);

        try
        {
            var result = await translationService.TranslateChaptersAsync(inputs, modelKey, glossary, null, ct);
            var chapterDtos = result.Chapters
                .Select(c => new ChapterResponseDto(c.Id, c.Title, c.Translation))
                .ToList();

            return TypedResults.Ok(new BatchTranslateResponseDto(
                modelKey,
                chapterDtos,
                (long)Math.Round(result.ElapsedMs)));
        }
        catch (DirectoryNotFoundException)
        {
            return TypedResults.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static IReadOnlyList<GlossaryItemDto>? NormalizeGlossary(
        IReadOnlyList<GlossaryItemDto>? items,
        bool enableT2S)
    {
        if (!enableT2S || items is null || items.Count == 0)
            return items;

        var normalized = new List<GlossaryItemDto>(items.Count);
        foreach (var item in items)
        {
            string source = string.IsNullOrEmpty(item.Source)
                ? item.Source
                : TraditionalToSimplifiedConverter.Convert(item.Source);
            normalized.Add(item with { Source = source });
        }

        return normalized;
    }

    private List<GlossaryEntry>? BuildEffectiveGlossary(
        IReadOnlyList<GlossaryItemDto>? requestItems,
        IReadOnlyList<string?> texts)
    {
        List<GlossaryEntry>? merged = null;
        HashSet<string>? seenSources = null;

        if (requestItems is { Count: > 0 })
        {
            merged = new List<GlossaryEntry>(requestItems.Count);
            seenSources = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in requestItems)
            {
                merged.Add(new GlossaryEntry(item.Source, item.Target, item.Enabled));
                seenSources.Add(item.Source);
            }
        }

        foreach (string? text in texts)
        {
            if (string.IsNullOrWhiteSpace(text))
                continue;

            var matches = dictionaryService.ExtractMatches(text);
            if (matches.Count == 0)
                continue;

            merged ??= new List<GlossaryEntry>(matches.Count);
            seenSources ??= new HashSet<string>(StringComparer.Ordinal);
            foreach (var match in matches)
            {
                if (seenSources.Add(match.Source))
                    merged.Add(match);
            }
        }

        return merged;
    }
}
