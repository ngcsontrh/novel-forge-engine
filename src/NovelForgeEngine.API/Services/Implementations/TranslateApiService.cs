using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using NovelForgeEngine.AI;
using NovelForgeEngine.API.Dtos;

namespace NovelForgeEngine.API.Services;

/// <inheritdoc cref="ITranslateApiService" />
internal sealed class TranslateApiService(
    ITranslationService translationService,
    ModelSelectionOptions selectionOptions) : ITranslateApiService
{
    private const int MaxTextBytes = 20 * 1024 * 1024;
    private const int MaxBatchChapters = 200;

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

        var glossary = MapGlossary(request.Glossary);

        try
        {
            if (!string.IsNullOrWhiteSpace(request.Title))
            {
                var batchResult = await translationService.TranslateChaptersAsync(
                    [new ChapterInput("single", request.Text, request.Title)],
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

            var result = await translationService.TranslateAsync(request.Text, modelKey, glossary, null, ct);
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

        var inputs = request.Chapters
            .Select(c => new ChapterInput(c.Id, c.Text, c.Title))
            .ToList();
        var glossary = MapGlossary(request.Glossary);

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

    private static List<GlossaryEntry>? MapGlossary(IReadOnlyList<GlossaryItemDto>? items)
    {
        if (items is null || items.Count == 0)
            return null;

        var list = new List<GlossaryEntry>(items.Count);
        foreach (var item in items)
            list.Add(new GlossaryEntry(item.Source, item.Target, item.Enabled));
        return list;
    }
}
