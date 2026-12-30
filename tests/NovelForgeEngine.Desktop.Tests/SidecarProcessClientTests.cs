using Microsoft.Extensions.Logging.Abstractions;
using NovelForgeEngine.Desktop.Services.Sidecar;

namespace NovelForgeEngine.Desktop.Tests;

public sealed class SidecarProcessClientTests
{
    private const string MockSidecarScript = """
        import json, sys, time

        sys.stderr.write("mock-sidecar-boot\n")
        sys.stderr.flush()

        for raw in sys.stdin:
            raw = raw.strip()
            if not raw:
                continue
            req = json.loads(raw)
            rid = req.get("id")
            method = req.get("method")
            params = req.get("params") or {}

            def send(obj):
                sys.stdout.write(json.dumps(obj, ensure_ascii=False) + "\n")
                sys.stdout.flush()

            if method == "health":
                sys.stdout.write("not-json-noise\n")
                sys.stdout.flush()
                send({
                    "id": rid,
                    "ok": True,
                    "result": {
                        "ok": True,
                        "defaultModel": "hachimi60",
                        "defaultDtype": "fp32",
                        "inferenceLoadedModels": [],
                        "models": [
                            {
                                "id": "hachimi60",
                                "dtype": "fp32",
                                "name": "HachimiMT-60",
                                "available": True,
                                "loaded": False,
                                "supportedPairs": [{"source": "zh", "target": "vi"}]
                            }
                        ]
                    }
                })
            elif method == "models":
                send({
                    "id": rid,
                    "ok": True,
                    "result": {
                        "models": [
                            {
                                "id": "hachimi60",
                                "dtype": "int8",
                                "name": "HachimiMT-60 INT8",
                                "available": False,
                                "loaded": False,
                                "supportedPairs": [{"source": "zh", "target": "vi"}]
                            }
                        ]
                    }
                })
            elif method == "dictionary":
                send({
                    "id": rid,
                    "ok": True,
                    "result": {
                        "available": True,
                        "entryCount": 42,
                        "files": ["names_1.txt"]
                    }
                })
            elif method == "translate":
                if params.get("text") == "FAIL":
                    send({
                        "id": rid,
                        "ok": False,
                        "error": {"code": "validation_error", "message": "Text rejected by mock."}
                    })
                elif params.get("text") == "CRASH":
                    sys.exit(1)
                elif params.get("text") == "SLOW":
                    pass
                else:
                    send({
                        "id": rid,
                        "ok": True,
                        "result": {
                            "model": params.get("model") or "hachimi60",
                            "translation": "VI:" + params["text"],
                            "elapsedMs": 15,
                            "title": "VI:" + params["title"] if params.get("title") else None
                        }
                    })
            elif method == "translate_batch":
                chapters = params.get("chapters") or []
                send({
                    "id": rid,
                    "ok": True,
                    "result": {
                        "model": params.get("model") or "hachimi60",
                        "elapsedMs": 27,
                        "chapters": [
                            {
                                "id": ch["id"],
                                "title": ("VI:" + ch["title"]) if ch.get("title") else None,
                                "translation": "VI:" + ch["text"]
                            }
                            for ch in chapters
                        ]
                    }
                })
            elif method == "download_model":
                for pct in (25, 100):
                    send({
                        "id": rid,
                        "event": "download_progress",
                        "data": {
                            "model": params.get("model") or "hachimi60",
                            "dtype": params.get("dtype") or "int8",
                            "file": "model.onnx",
                            "fileIndex": 1,
                            "fileCount": 1,
                            "downloadedBytes": pct,
                            "totalBytes": 100,
                            "percent": pct,
                            "skipped": False
                        }
                    })
                send({
                    "id": rid,
                    "ok": True,
                    "result": {
                        "model": params.get("model") or "hachimi60",
                        "dtype": params.get("dtype") or "int8",
                        "directory": "/tmp/mock-model",
                        "downloadedFiles": 1,
                        "skippedFiles": 0
                    }
                })
            elif method == "cancel":
                send({
                    "id": params.get("targetId"),
                    "event": "cancel_seen",
                    "data": {"targetId": params.get("targetId")}
                })
                send({
                    "id": rid,
                    "ok": True,
                    "result": {"targetId": params.get("targetId"), "cancelled": True}
                })
            elif method == "shutdown":
                send({
                    "id": rid,
                    "ok": True,
                    "result": {"stopping": True}
                })
                break
        """;

    private static SidecarProcessClient CreateMockClient() =>
        new(NullLogger<SidecarProcessClient>.Instance, () => ("python3", ["-c", MockSidecarScript], null));

    [Fact]
    public async Task HealthModelsDictionary_WithMockSidecar_ReturnsExpectedPayloads()
    {
        await using var client = CreateMockClient();
        var ct = TestContext.Current.CancellationToken;

        var health = await client.GetHealthAsync(ct);
        Assert.True(health.Ok);
        Assert.Equal("hachimi60", health.DefaultModel);
        Assert.Equal("fp32", health.DefaultDtype);
        Assert.Single(health.Models);
        Assert.True(client.IsRunning);

        var models = await client.GetModelsAsync(ct);
        Assert.Single(models.Models);
        Assert.Equal("int8", models.Models[0].Dtype);

        var dict = await client.GetDictionaryStatusAsync(ct);
        Assert.True(dict.Available);
        Assert.Equal(42, dict.EntryCount);
        Assert.Equal(["names_1.txt"], dict.Files);

        await client.ShutdownAsync(ct);
        Assert.False(client.IsRunning);
    }

    [Fact]
    public async Task TranslateAsync_ReturnsTranslatedTextAndTitle()
    {
        await using var client = CreateMockClient();
        var ct = TestContext.Current.CancellationToken;

        var result = await client.TranslateAsync(
            new TranslateParamsDto(
                Text: "你好",
                Title: "第一章",
                Model: "hachimi60",
                Dtype: "int8",
                Glossary: [new GlossaryItemDto("你好", "Xin chào")]),
            ct);

        Assert.Equal("hachimi60", result.Model);
        Assert.Equal("VI:你好", result.Translation);
        Assert.Equal("VI:第一章", result.Title);
        Assert.Equal(15, result.ElapsedMs);
    }

    [Fact]
    public async Task TranslateAsync_WhenSidecarReturnsError_ThrowsSidecarException()
    {
        await using var client = CreateMockClient();
        var ct = TestContext.Current.CancellationToken;

        var ex = await Assert.ThrowsAsync<SidecarException>(() =>
            client.TranslateAsync(new TranslateParamsDto("FAIL"), ct));

        Assert.Equal("validation_error", ex.Code);
        Assert.Equal("Text rejected by mock.", ex.Message);
    }

    [Fact]
    public async Task TranslateBatchAsync_ReturnsOrderedChapters()
    {
        await using var client = CreateMockClient();
        var ct = TestContext.Current.CancellationToken;

        var result = await client.TranslateBatchAsync(
            new BatchTranslateParamsDto(
                Chapters:
                [
                    new ChapterRequestDto("ch1", "甲", "头"),
                    new ChapterRequestDto("ch2", "乙"),
                ]),
            ct);

        Assert.Equal(2, result.Chapters.Count);
        Assert.Equal("ch1", result.Chapters[0].Id);
        Assert.Equal("VI:头", result.Chapters[0].Title);
        Assert.Equal("VI:甲", result.Chapters[0].Translation);
        Assert.Equal("ch2", result.Chapters[1].Id);
        Assert.Null(result.Chapters[1].Title);
        Assert.Equal("VI:乙", result.Chapters[1].Translation);
    }

    [Fact]
    public async Task DownloadModelAsync_RoutesProgressEventsToCallerAndGlobalEvent()
    {
        await using var client = CreateMockClient();
        var ct = TestContext.Current.CancellationToken;

        var reportedPercents = new List<int>();
        var progress = new SyncProgress<DownloadProgressEventDto>(ev => reportedPercents.Add(ev.Percent));

        var globalEvents = new List<string>();
        client.EventReceived += (_, ev) => globalEvents.Add(ev.Event);

        var result = await client.DownloadModelAsync(
            new DownloadModelParamsDto(Model: "hachimi60", Dtype: "int8"),
            progress,
            ct);

        Assert.Equal([25, 100], reportedPercents);
        Assert.Equal(["download_progress", "download_progress"], globalEvents);
        Assert.Equal(1, result.DownloadedFiles);
        Assert.Equal(0, result.SkippedFiles);
        Assert.Equal("/tmp/mock-model", result.Directory);
    }

    [Fact]
    public async Task EnsureStarted_WhenBinaryMissing_ThrowsBinaryNotFoundSidecarException()
    {
        await using var client = new SidecarProcessClient(
            NullLogger<SidecarProcessClient>.Instance,
            static () => (null, [], null));

        var ex = await Assert.ThrowsAsync<SidecarException>(() =>
            client.GetHealthAsync(TestContext.Current.CancellationToken));

        Assert.Equal("binary_not_found", ex.Code);
    }

    [Fact]
    public async Task TranslateAsync_WhenCancelled_SendsCancelCommandAndThrowsOperationCanceled()
    {
        await using var client = CreateMockClient();
        var ct = TestContext.Current.CancellationToken;
        _ = await client.GetHealthAsync(ct);

        var cancelSeen = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.EventReceived += (_, ev) =>
        {
            if (string.Equals(ev.Event, "cancel_seen", StringComparison.Ordinal))
                cancelSeen.TrySetResult(true);
        };

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var translateTask = client.TranslateAsync(new TranslateParamsDto("SLOW"), cts.Token);

        await Task.Delay(150, ct);
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => translateTask);
        bool sawCancel = await cancelSeen.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.True(sawCancel);
    }

    [Fact]
    public async Task TranslateAsync_WhenSidecarExitsUnexpectedly_ThrowsProcessExitedSidecarException()
    {
        await using var client = CreateMockClient();
        var ct = TestContext.Current.CancellationToken;

        var ex = await Assert.ThrowsAsync<SidecarException>(() =>
            client.TranslateAsync(new TranslateParamsDto("CRASH"), ct));

        Assert.Equal("process_exited", ex.Code);
    }

    [Fact]
    public async Task RealCliSidecar_HealthModelsDictionaryShutdown_Succeeds()
    {
        var (exePath, _) = SidecarBinaryLocator.Resolve();
        if (exePath is null)
            Assert.Skip("NovelForgeEngine.Cli is not built in bin/Debug or bin/Release.");

        await using var client = new SidecarProcessClient(NullLogger<SidecarProcessClient>.Instance);
        var ct = TestContext.Current.CancellationToken;

        var health = await client.GetHealthAsync(ct);
        Assert.True(health.Ok);
        Assert.False(string.IsNullOrWhiteSpace(health.DefaultModel));
        Assert.True(client.IsRunning);

        var models = await client.GetModelsAsync(ct);
        Assert.NotNull(models.Models);

        var dict = await client.GetDictionaryStatusAsync(ct);
        Assert.NotNull(dict.Files);

        await client.ShutdownAsync(ct);
        Assert.False(client.IsRunning);
    }

    private sealed class SyncProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }
}
