using System.Text.Json;
using NovelForgeEngine.AI;
using NovelForgeEngine.Cli.Configuration;
using NovelForgeEngine.Cli.Dtos;
using NovelForgeEngine.Cli.Services;

namespace NovelForgeEngine.Cli.Tests;

/// <summary>
/// Unit tests for <see cref="SidecarDispatcher"/>.
/// </summary>
public sealed class SidecarDispatcherTests : IDisposable
{
    private readonly FakeTranslatorManager _manager = new();
    private readonly FakeTranslationService _translator = new();
    private readonly FakeDictionaryService _dictionary = new();
    private readonly FakeModelDownloadService _downloader = new();
    private readonly SidecarDispatcher _dispatcher;

    public SidecarDispatcherTests()
    {
        _dispatcher = new SidecarDispatcher(
            _manager,
            _translator,
            _dictionary,
            _downloader,
            new ModelSelectionOptions("hachimi60", "fp32"));
    }

    public void Dispose()
    {
        _translator.Dispose();
        _manager.Dispose();
    }

    [Fact]
    public async Task DispatchAsync_Health_ReturnsDefaultsAndAvailableModelsOnly()
    {
        var response = await _dispatcher.DispatchAsync(
            new SidecarRequest("1", "health"),
            static _ => { },
            TestContext.Current.CancellationToken);

        Assert.Equal("1", response.Id);
        Assert.True(response.Ok);
        Assert.NotNull(response.Result);

        var health = JsonSerializer.Deserialize(response.Result.Value, CliJsonSerializerContext.Default.HealthResultDto);
        Assert.NotNull(health);
        Assert.True(health.Ok);
        Assert.Equal("hachimi60", health.DefaultModel);
        Assert.Equal("fp32", health.DefaultDtype);
        Assert.Single(health.InferenceLoadedModels);
        Assert.Equal("hachimi60:fp32", health.InferenceLoadedModels[0]);
        Assert.Single(health.Models);
        Assert.Equal("hachimi60", health.Models[0].Id);
        Assert.Equal("fp32", health.Models[0].Dtype);
    }

    [Fact]
    public async Task DispatchAsync_Models_ReturnsAvailableModelsOnly()
    {
        var response = await _dispatcher.DispatchAsync(
            new SidecarRequest("2", "models"),
            static _ => { },
            TestContext.Current.CancellationToken);

        Assert.True(response.Ok);
        Assert.NotNull(response.Result);

        var models = JsonSerializer.Deserialize(response.Result.Value, CliJsonSerializerContext.Default.ModelsResultDto);
        Assert.NotNull(models);
        Assert.Single(models.Models);
        Assert.Equal("hachimi60", models.Models[0].Id);
    }

    [Fact]
    public async Task DispatchAsync_Dictionary_ReturnsStatus()
    {
        var response = await _dispatcher.DispatchAsync(
            new SidecarRequest("3", "dictionary"),
            static _ => { },
            TestContext.Current.CancellationToken);

        Assert.True(response.Ok);
        Assert.NotNull(response.Result);

        var dict = JsonSerializer.Deserialize(response.Result.Value, CliJsonSerializerContext.Default.DictionaryStatusResultDto);
        Assert.NotNull(dict);
        Assert.True(dict.Available);
        Assert.Equal(2, dict.EntryCount);
        Assert.Equal(["Names.txt"], dict.Files);
    }

    [Fact]
    public async Task DispatchAsync_Translate_MergesGlossaryWithRequestPrecedence()
    {
        _dictionary.Matches =
        [
            new GlossaryEntry("林动", "Lâm Động", true),
            new GlossaryEntry("青阳镇", "Thanh Dương Trấn", true),
        ];

        var paramsEl = JsonSerializer.SerializeToElement(
            new TranslateParamsDto(
                Text: "林动来到青阳镇",
                Glossary: [new GlossaryItemDto("林动", "Lin Dong", "character", true)]),
            CliJsonSerializerContext.Default.TranslateParamsDto);

        var response = await _dispatcher.DispatchAsync(
            new SidecarRequest("4", "translate", paramsEl),
            static _ => { },
            TestContext.Current.CancellationToken);

        Assert.True(response.Ok);
        Assert.NotNull(response.Result);

        var result = JsonSerializer.Deserialize(response.Result.Value, CliJsonSerializerContext.Default.TranslateResultDto);
        Assert.NotNull(result);
        Assert.Equal("hachimi60:fp32", result.Model);
        Assert.Equal("VI:林动来到青阳镇", result.Translation);
        Assert.Null(result.Title);

        Assert.NotNull(_translator.LastGlossary);
        Assert.Equal(2, _translator.LastGlossary.Count);
        Assert.Equal("Lin Dong", _translator.LastGlossary.First(static g => g.Source == "林动").Target);
        Assert.Equal("Thanh Dương Trấn", _translator.LastGlossary.First(static g => g.Source == "青阳镇").Target);
    }

    [Fact]
    public async Task DispatchAsync_TranslateWithTitle_UsesBatchTranslation()
    {
        var paramsEl = JsonSerializer.SerializeToElement(
            new TranslateParamsDto(Text: "正文内容", Title: "第一章"),
            CliJsonSerializerContext.Default.TranslateParamsDto);

        var response = await _dispatcher.DispatchAsync(
            new SidecarRequest("5", "translate", paramsEl),
            static _ => { },
            TestContext.Current.CancellationToken);

        Assert.True(response.Ok);
        Assert.NotNull(response.Result);

        var result = JsonSerializer.Deserialize(response.Result.Value, CliJsonSerializerContext.Default.TranslateResultDto);
        Assert.NotNull(result);
        Assert.Equal("VI_TITLE:第一章", result.Title);
        Assert.Equal("VI_BODY:正文内容", result.Translation);
    }

    [Fact]
    public async Task DispatchAsync_TranslateEmptyText_ReturnsValidationError()
    {
        var paramsEl = JsonSerializer.SerializeToElement(
            new TranslateParamsDto(Text: "   "),
            CliJsonSerializerContext.Default.TranslateParamsDto);

        var response = await _dispatcher.DispatchAsync(
            new SidecarRequest("6", "translate", paramsEl),
            static _ => { },
            TestContext.Current.CancellationToken);

        Assert.False(response.Ok);
        Assert.Equal("validation_error", response.Error?.Code);
    }

    [Fact]
    public async Task DispatchAsync_TranslatePayloadTooLarge_ReturnsPayloadTooLargeError()
    {
        string oversized = new('中', (SidecarDispatcher.MaxTextBytes / 3) + 1);
        var paramsEl = JsonSerializer.SerializeToElement(
            new TranslateParamsDto(Text: oversized),
            CliJsonSerializerContext.Default.TranslateParamsDto);

        var response = await _dispatcher.DispatchAsync(
            new SidecarRequest("7", "translate", paramsEl),
            static _ => { },
            TestContext.Current.CancellationToken);

        Assert.False(response.Ok);
        Assert.Equal("payload_too_large", response.Error?.Code);
    }

    [Fact]
    public async Task DispatchAsync_TranslateUnknownModel_ReturnsValidationError()
    {
        var paramsEl = JsonSerializer.SerializeToElement(
            new TranslateParamsDto(Text: "你好", Model: "nonexistent", Dtype: "fp32"),
            CliJsonSerializerContext.Default.TranslateParamsDto);

        var response = await _dispatcher.DispatchAsync(
            new SidecarRequest("8", "translate", paramsEl),
            static _ => { },
            TestContext.Current.CancellationToken);

        Assert.False(response.Ok);
        Assert.Equal("validation_error", response.Error?.Code);
    }

    [Fact]
    public async Task DispatchAsync_TranslateDirectoryNotFound_ReturnsModelUnavailable()
    {
        _translator.ExceptionToThrow = new DirectoryNotFoundException("missing model");
        var paramsEl = JsonSerializer.SerializeToElement(
            new TranslateParamsDto(Text: "你好"),
            CliJsonSerializerContext.Default.TranslateParamsDto);

        var response = await _dispatcher.DispatchAsync(
            new SidecarRequest("9", "translate", paramsEl),
            static _ => { },
            TestContext.Current.CancellationToken);

        Assert.False(response.Ok);
        Assert.Equal("model_unavailable", response.Error?.Code);
    }

    [Fact]
    public async Task DispatchAsync_TranslateBatch_Success()
    {
        var paramsEl = JsonSerializer.SerializeToElement(
            new BatchTranslateParamsDto(
                [
                    new ChapterRequestDto("ch1", "第一段", "第一章"),
                    new ChapterRequestDto("ch2", "第二段"),
                ]),
            CliJsonSerializerContext.Default.BatchTranslateParamsDto);

        var response = await _dispatcher.DispatchAsync(
            new SidecarRequest("10", "translate_batch", paramsEl),
            static _ => { },
            TestContext.Current.CancellationToken);

        Assert.True(response.Ok);
        Assert.NotNull(response.Result);

        var result = JsonSerializer.Deserialize(response.Result.Value, CliJsonSerializerContext.Default.BatchTranslateResultDto);
        Assert.NotNull(result);
        Assert.Equal(2, result.Chapters.Count);
        Assert.Equal("ch1", result.Chapters[0].Id);
        Assert.Equal("VI_TITLE:第一章", result.Chapters[0].Title);
        Assert.Equal("VI_BODY:第一段", result.Chapters[0].Translation);
        Assert.Equal("ch2", result.Chapters[1].Id);
        Assert.Null(result.Chapters[1].Title);
    }

    [Fact]
    public async Task DispatchAsync_TranslateBatchValidationErrors_ReturnValidationError()
    {
        var emptyEl = JsonSerializer.SerializeToElement(
            new BatchTranslateParamsDto([]),
            CliJsonSerializerContext.Default.BatchTranslateParamsDto);
        var emptyResp = await _dispatcher.DispatchAsync(
            new SidecarRequest("11", "translate_batch", emptyEl),
            static _ => { },
            TestContext.Current.CancellationToken);
        Assert.False(emptyResp.Ok);
        Assert.Equal("validation_error", emptyResp.Error?.Code);

        var tooMany = Enumerable.Range(1, SidecarDispatcher.MaxBatchChapters + 1)
            .Select(static i => new ChapterRequestDto($"ch{i}", "你好"))
            .ToList();
        var tooManyEl = JsonSerializer.SerializeToElement(
            new BatchTranslateParamsDto(tooMany),
            CliJsonSerializerContext.Default.BatchTranslateParamsDto);
        var tooManyResp = await _dispatcher.DispatchAsync(
            new SidecarRequest("12", "translate_batch", tooManyEl),
            static _ => { },
            TestContext.Current.CancellationToken);
        Assert.False(tooManyResp.Ok);
        Assert.Equal("validation_error", tooManyResp.Error?.Code);

        var emptyBodyEl = JsonSerializer.SerializeToElement(
            new BatchTranslateParamsDto([new ChapterRequestDto("ch1", "   ")]),
            CliJsonSerializerContext.Default.BatchTranslateParamsDto);
        var emptyBodyResp = await _dispatcher.DispatchAsync(
            new SidecarRequest("13", "translate_batch", emptyBodyEl),
            static _ => { },
            TestContext.Current.CancellationToken);
        Assert.False(emptyBodyResp.Ok);
        Assert.Equal("validation_error", emptyBodyResp.Error?.Code);
    }

    [Fact]
    public async Task DispatchAsync_DownloadModel_ForwardsProgressEventsAndReturnsResult()
    {
        var events = new List<SidecarEvent>();
        _downloader.ProgressToEmit =
        [
            new DownloadProgressEventDto("hachimi40", "int8", "encoder_model.onnx", 1, 7, 50, 100, 50),
            new DownloadProgressEventDto("hachimi40", "int8", "encoder_model.onnx", 1, 7, 100, 100, 100),
        ];

        var paramsEl = JsonSerializer.SerializeToElement(
            new DownloadModelParamsDto(Model: "hachimi40", Dtype: "int8", Force: true),
            CliJsonSerializerContext.Default.DownloadModelParamsDto);

        var response = await _dispatcher.DispatchAsync(
            new SidecarRequest("dl-1", "download_model", paramsEl),
            events.Add,
            TestContext.Current.CancellationToken);

        Assert.True(response.Ok);
        Assert.NotNull(response.Result);
        Assert.Equal("hachimi40", _downloader.LastModel);
        Assert.Equal("int8", _downloader.LastDtype);
        Assert.Equal("main", _downloader.LastRevision);
        Assert.True(_downloader.LastForce);

        Assert.Equal(2, events.Count);
        Assert.All(events, static e =>
        {
            Assert.Equal("dl-1", e.Id);
            Assert.Equal("download_progress", e.Event);
        });

        var result = JsonSerializer.Deserialize(response.Result.Value, CliJsonSerializerContext.Default.DownloadModelResultDto);
        Assert.NotNull(result);
        Assert.Equal(7, result.DownloadedFiles);
    }

    [Fact]
    public async Task DispatchAsync_DownloadModelInvalidVariant_ReturnsValidationError()
    {
        var paramsEl = JsonSerializer.SerializeToElement(
            new DownloadModelParamsDto(Model: "unknown", Dtype: "fp32"),
            CliJsonSerializerContext.Default.DownloadModelParamsDto);

        var response = await _dispatcher.DispatchAsync(
            new SidecarRequest("dl-2", "download_model", paramsEl),
            static _ => { },
            TestContext.Current.CancellationToken);

        Assert.False(response.Ok);
        Assert.Equal("validation_error", response.Error?.Code);
    }

    [Fact]
    public async Task DispatchAsync_DownloadModelHttpFailure_ReturnsDownloadFailed()
    {
        _downloader.ExceptionToThrow = new HttpRequestException("HTTP 404");

        var response = await _dispatcher.DispatchAsync(
            new SidecarRequest("dl-3", "download_model"),
            static _ => { },
            TestContext.Current.CancellationToken);

        Assert.False(response.Ok);
        Assert.Equal("download_failed", response.Error?.Code);
    }

    [Fact]
    public async Task DispatchAsync_DownloadModelCancelled_ReturnsCancelled()
    {
        _downloader.ExceptionToThrow = new OperationCanceledException();

        var response = await _dispatcher.DispatchAsync(
            new SidecarRequest("dl-4", "download_model"),
            static _ => { },
            TestContext.Current.CancellationToken);

        Assert.False(response.Ok);
        Assert.Equal("cancelled", response.Error?.Code);
    }

    [Fact]
    public async Task DispatchAsync_UnknownMethod_ReturnsUnknownMethodError()
    {
        var response = await _dispatcher.DispatchAsync(
            new SidecarRequest("14", "does_not_exist"),
            static _ => { },
            TestContext.Current.CancellationToken);

        Assert.False(response.Ok);
        Assert.Equal("unknown_method", response.Error?.Code);
    }

    private sealed class FakeTranslatorManager : ITranslatorManager
    {
        public string DefaultModelId => "hachimi60:fp32";

        public IReadOnlyList<string> LoadedModels => ["hachimi60:fp32"];

        public bool HasModel(string modelId) =>
            string.Equals(modelId, "hachimi60:fp32", StringComparison.OrdinalIgnoreCase);

        public bool IsModelAvailable(string? modelId = null) => true;

        public IReadOnlyList<ModelStatus> GetModels() =>
        [
            new("hachimi60:fp32", "Hachimi 60 (FP32)", Available: true, Loaded: true, [new("zh", "vi")]),
            new("hachimi40:int8", "Hachimi 40 (INT8)", Available: false, Loaded: false, [new("zh", "vi")]),
        ];

        public void Preload(string? modelId = null)
        {
        }

        public void Dispose()
        {
        }
    }

    private sealed class FakeTranslationService : ITranslationService
    {
        public IReadOnlyList<GlossaryEntry>? LastGlossary { get; private set; }

        public Exception? ExceptionToThrow { get; set; }

        public string DefaultModelId => "hachimi60:fp32";

        public bool HasModel(string modelId) =>
            string.Equals(modelId, "hachimi60:fp32", StringComparison.OrdinalIgnoreCase);

        public Task<TranslationResult> TranslateAsync(
            string text,
            string? modelId = null,
            IReadOnlyList<GlossaryEntry>? glossary = null,
            TranslationRequestOptions? requestOptions = null,
            CancellationToken cancellationToken = default)
        {
            if (ExceptionToThrow is not null)
                throw ExceptionToThrow;

            LastGlossary = glossary;
            return Task.FromResult(new TranslationResult(
                Text: $"VI:{text}",
                ChunkCount: 1,
                OutputTokens: 1,
                ElapsedMs: 12.4));
        }

        public Task<BatchTranslationResult> TranslateChaptersAsync(
            IReadOnlyList<ChapterInput> chapters,
            string? modelId = null,
            IReadOnlyList<GlossaryEntry>? glossary = null,
            TranslationRequestOptions? requestOptions = null,
            CancellationToken cancellationToken = default)
        {
            if (ExceptionToThrow is not null)
                throw ExceptionToThrow;

            LastGlossary = glossary;
            var outputs = chapters
                .Select(static c => new ChapterTranslationResult(
                    c.Id,
                    c.Title is not null ? $"VI_TITLE:{c.Title}" : null,
                    $"VI_BODY:{c.Text}",
                    ChunkCount: 1,
                    OutputTokens: 1))
                .ToList();
            return Task.FromResult(new BatchTranslationResult(
                Chapters: outputs,
                TotalChunks: chapters.Count,
                TotalOutputTokens: chapters.Count,
                ElapsedMs: 25.6));
        }

        public void Dispose()
        {
        }
    }

    private sealed class FakeDictionaryService : IDictionaryService
    {
        public IReadOnlyList<GlossaryEntry> Matches { get; set; } = [];

        public DictionaryStatus GetStatus() => new(Available: true, EntryCount: 2, ["Names.txt"]);

        public IReadOnlyList<GlossaryEntry> ExtractMatches(string text) => Matches;
    }

    private sealed class FakeModelDownloadService : IModelDownloadService
    {
        public IReadOnlyList<DownloadProgressEventDto> ProgressToEmit { get; set; } = [];

        public Exception? ExceptionToThrow { get; set; }

        public string? LastModel { get; private set; }

        public string? LastDtype { get; private set; }

        public string? LastRevision { get; private set; }

        public bool LastForce { get; private set; }

        public Task<DownloadModelResultDto> DownloadAsync(
            string model,
            string dtype,
            string revision,
            string? hfToken,
            bool force,
            Action<DownloadProgressEventDto>? onProgress,
            CancellationToken cancellationToken)
        {
            if (ExceptionToThrow is not null)
                throw ExceptionToThrow;

            LastModel = model;
            LastDtype = dtype;
            LastRevision = revision;
            LastForce = force;

            foreach (var progress in ProgressToEmit)
                onProgress?.Invoke(progress);

            return Task.FromResult(new DownloadModelResultDto(
                model,
                dtype,
                $"/fake/models/{model}/{dtype}",
                DownloadedFiles: 7,
                SkippedFiles: 0));
        }
    }
}
