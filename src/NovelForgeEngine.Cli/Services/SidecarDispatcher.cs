using System.Text;
using System.Text.Json;
using NovelForgeEngine.AI;
using NovelForgeEngine.Cli.Configuration;
using NovelForgeEngine.Cli.Dtos;

namespace NovelForgeEngine.Cli.Services;

/// <inheritdoc cref="ISidecarDispatcher" />
internal sealed class SidecarDispatcher(
    ITranslatorManager manager,
    ITranslationService translationService,
    IDictionaryService dictionaryService,
    IModelDownloadService downloadService,
    ModelSelectionOptions selectionOptions) : ISidecarDispatcher
{
    internal const int MaxTextBytes = 20 * 1024 * 1024;
    internal const int MaxBatchChapters = 10;

    /// <inheritdoc />
    public async Task<SidecarResponse> DispatchAsync(
        SidecarRequest request,
        Action<SidecarEvent> emitEvent,
        CancellationToken cancellationToken)
    {
        if (string.Equals(request.Method, "health", StringComparison.OrdinalIgnoreCase))
            return Ok(request.Id, JsonSerializer.SerializeToElement(GetHealth(), CliJsonSerializerContext.Default.HealthResultDto));

        if (string.Equals(request.Method, "models", StringComparison.OrdinalIgnoreCase))
            return Ok(request.Id, JsonSerializer.SerializeToElement(GetModels(), CliJsonSerializerContext.Default.ModelsResultDto));

        if (string.Equals(request.Method, "dictionary", StringComparison.OrdinalIgnoreCase))
            return Ok(request.Id, JsonSerializer.SerializeToElement(GetDictionaryStatus(), CliJsonSerializerContext.Default.DictionaryStatusResultDto));

        if (string.Equals(request.Method, "translate", StringComparison.OrdinalIgnoreCase))
            return await HandleTranslateAsync(request, cancellationToken);

        if (string.Equals(request.Method, "translate_batch", StringComparison.OrdinalIgnoreCase))
            return await HandleTranslateBatchAsync(request, cancellationToken);

        if (string.Equals(request.Method, "download_model", StringComparison.OrdinalIgnoreCase))
            return await HandleDownloadModelAsync(request, emitEvent, cancellationToken);

        return Error(request.Id, "unknown_method", $"Unknown method: '{request.Method}'.");
    }

    private HealthResultDto GetHealth() =>
        new(
            Ok: true,
            DefaultModel: selectionOptions.DefaultModel,
            DefaultDtype: selectionOptions.DefaultDtype,
            InferenceLoadedModels: manager.LoadedModels,
            Models: GetAvailableModelDtos());

    private ModelsResultDto GetModels() =>
        new(GetAvailableModelDtos());

    private DictionaryStatusResultDto GetDictionaryStatus()
    {
        var status = dictionaryService.GetStatus();
        return new DictionaryStatusResultDto(status.Available, status.EntryCount, status.Files);
    }

    private List<ModelInfoDto> GetAvailableModelDtos() =>
        manager.GetModels()
            .Where(static m => m.Available)
            .Select(static m =>
            {
                var (id, dtype) = ModelSelectionOptions.ParseKey(m.Id);
                var pairs = m.SupportedPairs
                    .Select(static p => new LanguagePairDto(p.Source, p.Target))
                    .ToList();
                return new ModelInfoDto(id, dtype, m.Name, m.Available, m.Loaded, pairs);
            })
            .ToList();

    private async Task<SidecarResponse> HandleTranslateAsync(SidecarRequest request, CancellationToken cancellationToken)
    {
        if (request.Params is not { ValueKind: JsonValueKind.Object } paramsElement)
            return Error(request.Id, "validation_error", "Params object is required for 'translate'.");

        TranslateParamsDto? payload;
        try
        {
            payload = JsonSerializer.Deserialize(paramsElement, CliJsonSerializerContext.Default.TranslateParamsDto);
        }
        catch (JsonException ex)
        {
            return Error(request.Id, "invalid_params", $"Invalid 'translate' params: {ex.Message}");
        }

        if (payload is null || string.IsNullOrWhiteSpace(payload.Text))
            return Error(request.Id, "validation_error", "Text must not be empty.");

        long byteCount = Encoding.UTF8.GetByteCount(payload.Text)
            + (payload.Title is not null ? Encoding.UTF8.GetByteCount(payload.Title) : 0);
        if (byteCount > MaxTextBytes)
            return Error(request.Id, "payload_too_large", $"Payload exceeds maximum of {MaxTextBytes} bytes.");

        var (modelName, dtype, modelKey) = selectionOptions.Resolve(payload.Model, payload.Dtype);
        if (!translationService.HasModel(modelKey))
            return Error(request.Id, "validation_error", $"Unknown model or dtype: model='{modelName}', dtype='{dtype}'.");

        var glossary = BuildEffectiveGlossary(payload.Glossary, [payload.Text, payload.Title]);

        try
        {
            if (!string.IsNullOrWhiteSpace(payload.Title))
            {
                var batchResult = await translationService.TranslateChaptersAsync(
                    [new ChapterInput("single", payload.Text, payload.Title)],
                    modelKey,
                    glossary,
                    null,
                    cancellationToken);
                var translated = batchResult.Chapters[0];
                var dto = new TranslateResultDto(
                    modelKey,
                    translated.Translation,
                    (long)Math.Round(batchResult.ElapsedMs),
                    translated.Title);
                return Ok(request.Id, JsonSerializer.SerializeToElement(dto, CliJsonSerializerContext.Default.TranslateResultDto));
            }

            var result = await translationService.TranslateAsync(payload.Text, modelKey, glossary, null, cancellationToken);
            var singleDto = new TranslateResultDto(
                modelKey,
                result.Text,
                (long)Math.Round(result.ElapsedMs));
            return Ok(request.Id, JsonSerializer.SerializeToElement(singleDto, CliJsonSerializerContext.Default.TranslateResultDto));
        }
        catch (OperationCanceledException)
        {
            return Error(request.Id, "cancelled", "Translation request was cancelled.");
        }
        catch (DirectoryNotFoundException)
        {
            return Error(request.Id, "model_unavailable", $"Model files for '{modelKey}' are not available on disk.");
        }
    }

    private async Task<SidecarResponse> HandleTranslateBatchAsync(SidecarRequest request, CancellationToken cancellationToken)
    {
        if (request.Params is not { ValueKind: JsonValueKind.Object } paramsElement)
            return Error(request.Id, "validation_error", "Params object is required for 'translate_batch'.");

        BatchTranslateParamsDto? payload;
        try
        {
            payload = JsonSerializer.Deserialize(paramsElement, CliJsonSerializerContext.Default.BatchTranslateParamsDto);
        }
        catch (JsonException ex)
        {
            return Error(request.Id, "invalid_params", $"Invalid 'translate_batch' params: {ex.Message}");
        }

        if (payload?.Chapters is null || payload.Chapters.Count == 0)
            return Error(request.Id, "validation_error", "Chapters list must not be empty.");

        if (payload.Chapters.Count > MaxBatchChapters)
            return Error(request.Id, "validation_error", $"Batch exceeds maximum of {MaxBatchChapters} chapters.");

        long totalBytes = 0;
        foreach (var ch in payload.Chapters)
        {
            if (string.IsNullOrWhiteSpace(ch.Text))
                return Error(request.Id, "validation_error", $"Chapter '{ch.Id}' text must not be empty.");

            totalBytes += Encoding.UTF8.GetByteCount(ch.Text)
                + (ch.Title is not null ? Encoding.UTF8.GetByteCount(ch.Title) : 0);
            if (totalBytes > MaxTextBytes)
                return Error(request.Id, "payload_too_large", $"Payload exceeds maximum of {MaxTextBytes} bytes.");
        }

        var (modelName, dtype, modelKey) = selectionOptions.Resolve(payload.Model, payload.Dtype);
        if (!translationService.HasModel(modelKey))
            return Error(request.Id, "validation_error", $"Unknown model or dtype: model='{modelName}', dtype='{dtype}'.");

        var inputs = payload.Chapters
            .Select(static c => new ChapterInput(c.Id, c.Text, c.Title))
            .ToList();

        var textsToScan = new List<string?>(payload.Chapters.Count * 2);
        foreach (var ch in payload.Chapters)
        {
            textsToScan.Add(ch.Text);
            if (!string.IsNullOrWhiteSpace(ch.Title))
                textsToScan.Add(ch.Title);
        }

        var glossary = BuildEffectiveGlossary(payload.Glossary, textsToScan);

        try
        {
            var result = await translationService.TranslateChaptersAsync(inputs, modelKey, glossary, null, cancellationToken);
            var chapterDtos = result.Chapters
                .Select(static c => new ChapterResponseDto(c.Id, c.Title, c.Translation))
                .ToList();
            var dto = new BatchTranslateResultDto(modelKey, chapterDtos, (long)Math.Round(result.ElapsedMs));
            return Ok(request.Id, JsonSerializer.SerializeToElement(dto, CliJsonSerializerContext.Default.BatchTranslateResultDto));
        }
        catch (OperationCanceledException)
        {
            return Error(request.Id, "cancelled", "Batch translation request was cancelled.");
        }
        catch (DirectoryNotFoundException)
        {
            return Error(request.Id, "model_unavailable", $"Model files for '{modelKey}' are not available on disk.");
        }
    }

    private async Task<SidecarResponse> HandleDownloadModelAsync(
        SidecarRequest request,
        Action<SidecarEvent> emitEvent,
        CancellationToken cancellationToken)
    {
        DownloadModelParamsDto payload;
        if (request.Params is null || request.Params.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            payload = new DownloadModelParamsDto();
        }
        else if (request.Params.Value.ValueKind == JsonValueKind.Object)
        {
            try
            {
                payload = JsonSerializer.Deserialize(request.Params.Value, CliJsonSerializerContext.Default.DownloadModelParamsDto)
                    ?? new DownloadModelParamsDto();
            }
            catch (JsonException ex)
            {
                return Error(request.Id, "invalid_params", $"Invalid 'download_model' params: {ex.Message}");
            }
        }
        else
        {
            return Error(request.Id, "validation_error", "Params must be an object for 'download_model'.");
        }

        var (model, dtype, _) = selectionOptions.Resolve(payload.Model, payload.Dtype);
        if (!ModelDownloadService.IsSupportedVariant(model, dtype))
        {
            return Error(
                request.Id,
                "validation_error",
                $"Unsupported model or dtype for download: model='{model}', dtype='{dtype}'. Expected 'hachimi60'/'hachimi40' ('fp32'/'int8') or 'hachimi2-30' ('int8').");
        }

        string revision = string.IsNullOrWhiteSpace(payload.Revision) ? "main" : payload.Revision.Trim();

        try
        {
            var result = await downloadService.DownloadAsync(
                model,
                dtype,
                revision,
                payload.HfToken,
                payload.Force,
                progress => emitEvent(new SidecarEvent(
                    request.Id,
                    "download_progress",
                    JsonSerializer.SerializeToElement(progress, CliJsonSerializerContext.Default.DownloadProgressEventDto))),
                cancellationToken);

            return Ok(request.Id, JsonSerializer.SerializeToElement(result, CliJsonSerializerContext.Default.DownloadModelResultDto));
        }
        catch (OperationCanceledException)
        {
            return Error(request.Id, "cancelled", "Model download was cancelled.");
        }
        catch (HttpRequestException ex)
        {
            return Error(request.Id, "download_failed", ex.Message);
        }
        catch (IOException ex)
        {
            return Error(request.Id, "download_failed", ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return Error(request.Id, "download_failed", ex.Message);
        }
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

    private static SidecarResponse Ok(string? id, JsonElement result) =>
        new(id, Ok: true, Result: result);

    private static SidecarResponse Error(string? id, string code, string message) =>
        new(id, Ok: false, Error: new SidecarError(code, message));
}
