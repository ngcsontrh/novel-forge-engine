using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using NovelForgeEngine.AI;
using NovelForgeEngine.API.Dtos;

namespace NovelForgeEngine.API.Services;

/// <inheritdoc cref="ITranslateApiService" />
internal sealed class TranslateApiService(ITranslationService translationService) : ITranslateApiService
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

        if (Encoding.UTF8.GetByteCount(request.Text) > MaxTextBytes)
            return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);

        var modelId = string.IsNullOrWhiteSpace(request.Model) ? translationService.DefaultModelId : request.Model;
        if (!translationService.HasModel(modelId))
            return TypedResults.UnprocessableEntity(new ApiError($"Unknown model: '{modelId}'."));

        var glossary = MapGlossary(request.Glossary);
        var reqOpts = new TranslationRequestOptions(request.MaxNewTokens, request.NumBeams, request.BatchSize);

        try
        {
            var result = await translationService.TranslateAsync(request.Text, modelId, glossary, reqOpts, ct);
            return TypedResults.Ok(new TranslateResponseDto(
                modelId,
                result.Text,
                result.ChunkCount,
                result.OutputTokens,
                (long)Math.Round(result.ElapsedMs),
                Math.Round(result.TokensPerSecond, 1)));
        }
        catch (DirectoryNotFoundException)
        {
            return TypedResults.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    /// <inheritdoc />
    public async Task<Results<Ok<TranslateResponseDto>, BadRequest<ApiError>, UnprocessableEntity<ApiError>, StatusCodeHttpResult>> TranslateFileAsync(
        HttpRequest httpRequest,
        CancellationToken ct)
    {
        if (!httpRequest.HasFormContentType)
            return TypedResults.BadRequest(new ApiError("Expected multipart/form-data."));

        var form = await httpRequest.ReadFormAsync(ct);
        var file = form.Files.GetFile("file");
        if (file is null || file.Length == 0)
            return TypedResults.BadRequest(new ApiError("Missing or empty 'file' field."));

        if (file.Length > MaxTextBytes)
            return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);

        var modelId = form.TryGetValue("model", out var mVal) && !string.IsNullOrWhiteSpace(mVal)
            ? mVal.ToString()
            : translationService.DefaultModelId;
        if (!translationService.HasModel(modelId))
            return TypedResults.UnprocessableEntity(new ApiError($"Unknown model: '{modelId}'."));

        int? maxNewTokens = form.TryGetValue("max_new_tokens", out var mntVal) && int.TryParse(mntVal, out var mnt) ? mnt : null;
        int? numBeams = form.TryGetValue("num_beams", out var nbVal) && int.TryParse(nbVal, out var nb) ? nb : null;
        int? batchSize = form.TryGetValue("batch_size", out var bsVal) && int.TryParse(bsVal, out var bs) ? bs : null;

        using var ms = new MemoryStream((int)file.Length);
        await file.CopyToAsync(ms, ct);
        string sourceText = DecodeTextBytes(ms.ToArray());
        if (string.IsNullOrWhiteSpace(sourceText))
            return TypedResults.UnprocessableEntity(new ApiError("File contains no text."));

        var reqOpts = new TranslationRequestOptions(maxNewTokens, numBeams, batchSize);

        try
        {
            var result = await translationService.TranslateAsync(sourceText, modelId, null, reqOpts, ct);
            return TypedResults.Ok(new TranslateResponseDto(
                modelId,
                result.Text,
                result.ChunkCount,
                result.OutputTokens,
                (long)Math.Round(result.ElapsedMs),
                Math.Round(result.TokensPerSecond, 1)));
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

        var modelId = string.IsNullOrWhiteSpace(request.Model) ? translationService.DefaultModelId : request.Model;
        if (!translationService.HasModel(modelId))
            return TypedResults.UnprocessableEntity(new ApiError($"Unknown model: '{modelId}'."));

        var inputs = request.Chapters
            .Select(c => new ChapterInput(c.Id, c.Text, c.Title))
            .ToList();
        var glossary = MapGlossary(request.Glossary);
        var reqOpts = new TranslationRequestOptions(request.MaxNewTokens, request.NumBeams, request.BatchSize);

        try
        {
            var result = await translationService.TranslateChaptersAsync(inputs, modelId, glossary, reqOpts, ct);
            var chapterDtos = result.Chapters
                .Select(c => new ChapterResponseDto(c.Id, c.Title, c.Translation, c.ChunkCount, c.OutputTokens))
                .ToList();

            return TypedResults.Ok(new BatchTranslateResponseDto(
                modelId,
                chapterDtos,
                result.TotalChunks,
                result.TotalOutputTokens,
                (long)Math.Round(result.ElapsedMs),
                Math.Round(result.TokensPerSecond, 1)));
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

    private static string DecodeTextBytes(byte[] data)
    {
        if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xFE)
            return Encoding.Unicode.GetString(data, 2, data.Length - 2);
        if (data.Length >= 2 && data[0] == 0xFE && data[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(data, 2, data.Length - 2);
        if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF)
            return Encoding.UTF8.GetString(data, 3, data.Length - 3);
        return Encoding.UTF8.GetString(data);
    }
}
