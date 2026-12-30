using System.Collections.ObjectModel;
using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Sidecar;
using NovelForgeEngine.Desktop.Services.Updates;
using NovelForgeEngine.Desktop.ViewModels;

namespace NovelForgeEngine.Desktop.Tests;

public sealed class MainViewModelTests
{
    [Fact]
    public async Task CheckHealthCommand_OnSuccess_UpdatesStatusAndModels()
    {
        var fake = new FakeSidecarClient
        {
            ExecutablePath = "/fake/NovelForgeEngine.Cli",
            HealthResponse = new HealthResultDto(
                Ok: true,
                DefaultModel: "hachimi60",
                DefaultDtype: "fp32",
                InferenceLoadedModels: ["hachimi60-fp32"],
                Models:
                [
                    new ModelInfoDto("hachimi60", "fp32", "HachimiMT-60", Available: true, Loaded: true, [])
                ]),
        };
        var vm = new MainViewModel(fake);

        await vm.CheckHealthCommand.ExecuteAsync(null);

        Assert.Equal("Healthy · default=hachimi60 (fp32) · loaded=1", vm.StatusText);
        Assert.Equal("/fake/NovelForgeEngine.Cli", vm.DetailText);
        Assert.Single(vm.Models);
        Assert.Contains("available, loaded", vm.Models[0], StringComparison.Ordinal);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task LoadModelsCommand_OnSidecarError_DisplaysErrorAndResetsIsBusy()
    {
        var fake = new FakeSidecarClient
        {
            ErrorToThrow = new SidecarException("binary_not_found", "CLI missing"),
        };
        var vm = new MainViewModel(fake);

        await vm.LoadModelsCommand.ExecuteAsync(null);

        Assert.Equal("Error: CLI missing", vm.StatusText);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task LoadModelsCommand_OnSuccess_UpdatesModelsListAndStatus()
    {
        var fake = new FakeSidecarClient
        {
            ExecutablePath = "/fake/NovelForgeEngine.Cli",
            ModelsResponse = new ModelsResultDto(
            [
                new ModelInfoDto("hachimi60", "int8", "HachimiMT-60 INT8", Available: false, Loaded: false, []),
                new ModelInfoDto("hachimi60", "fp32", "HachimiMT-60 FP32", Available: true, Loaded: false, []),
            ]),
        };
        var vm = new MainViewModel(fake);

        await vm.LoadModelsCommand.ExecuteAsync(null);

        Assert.Equal("Loaded 2 model entries.", vm.StatusText);
        Assert.Equal("/fake/NovelForgeEngine.Cli", vm.DetailText);
        Assert.Equal(2, vm.Models.Count);
        Assert.Contains("[missing]", vm.Models[0], StringComparison.Ordinal);
        Assert.Contains("[available]", vm.Models[1], StringComparison.Ordinal);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task CheckHealthCommand_WhenCancelled_DisplaysCancelledStatusAndResetsIsBusy()
    {
        var fake = new FakeSidecarClient
        {
            ErrorToThrow = new OperationCanceledException(),
        };
        var vm = new MainViewModel(fake);

        await vm.CheckHealthCommand.ExecuteAsync(null);

        Assert.Equal("Health check cancelled.", vm.StatusText);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task DownloadModelCommand_OnSuccess_ReportsProgressAndRefreshesModels()
    {
        var fake = new FakeSidecarClient
        {
            ModelsResponse = new ModelsResultDto(
            [
                new ModelInfoDto("hachimi60", "int8", "HachimiMT-60 INT8", Available: true, Loaded: false, []),
            ]),
            DownloadResult = new DownloadModelResultDto(
                Model: "hachimi60",
                Dtype: "int8",
                Directory: "/fake/models/HachimiMT-60-QT-ONNX/int8",
                DownloadedFiles: 7,
                SkippedFiles: 0),
        };
        var vm = new MainViewModel(fake);

        await vm.DownloadModelCommand.ExecuteAsync(null);

        Assert.False(vm.IsDownloadingModel);
        Assert.Equal(100, vm.ModelDownloadPercent);
        Assert.Contains("Hoàn tất: hachimi60 (int8)", vm.ModelDownloadStatusText, StringComparison.Ordinal);
        Assert.Single(vm.AvailableAiModels);
        Assert.Contains("hachimi60 (int8)", vm.AvailableAiModels[0], StringComparison.Ordinal);

        var installedItem = vm.ModelCatalog.Single(m => m.ModelId == "hachimi60" && m.Dtype == "int8");
        var missingItem = vm.ModelCatalog.Single(m => m.ModelId == "hachimi60" && m.Dtype == "fp32");
        Assert.True(installedItem.IsInstalled);
        Assert.Equal("Đã cài", installedItem.StatusLabel);
        Assert.Equal("Tải lại", installedItem.ActionLabel);
        Assert.False(missingItem.IsInstalled);
        Assert.Equal("Chưa cài", missingItem.StatusLabel);
        Assert.Equal("Tải về", missingItem.ActionLabel);
    }

    [Fact]
    public async Task DownloadModelCommand_OnError_ShowsErrorAndResetsState()
    {
        var fake = new FakeSidecarClient
        {
            ErrorToThrow = new SidecarException("download_failed", "Network error"),
        };
        var vm = new MainViewModel(fake);

        await vm.DownloadModelCommand.ExecuteAsync(null);

        Assert.False(vm.IsDownloadingModel);
        Assert.Contains("Network error", vm.ModelDownloadStatusText, StringComparison.Ordinal);
        Assert.Contains("Không thể tải model", vm.ToastMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TranslateSingleAndBatch_PassesSelectedModelAndDtype_AndChunksByBatchSize()
    {
        var fake = new FakeSidecarClient
        {
            ModelsResponse = new ModelsResultDto(
            [
                new ModelInfoDto("hachimi60", "int8", "HachimiMT-60 INT8", Available: true, Loaded: false, [new LanguagePairDto("zh", "vi")]),
                new ModelInfoDto("hachimi40", "fp32", "HachimiMT-40 FP32", Available: true, Loaded: false, [new LanguagePairDto("zh", "vi")]),
            ]),
        };
        var vm = new MainViewModel(fake);
        var book = CreateTestBookWithChapters(3);
        vm.Books.Add(book);
        vm.ActiveBook = book;

        await vm.LoadModelsCommand.ExecuteAsync(null);
        vm.SelectedAiModelIndex = 1;

        // Single chapter translate passes selected model and dtype
        await vm.TranslateSingleChapterCommand.ExecuteAsync(null);
        Assert.NotNull(fake.LastTranslateRequest);
        Assert.Equal("hachimi40", fake.LastTranslateRequest.Model);
        Assert.Equal("fp32", fake.LastTranslateRequest.Dtype);
        Assert.Equal("VI:标题1", vm.TransTitle);
        Assert.Equal("VI:内容1", vm.TransContent);

        // Batch translate chunks by BatchSize (3 chapters, BatchSize=2 => chunks of 2 and 1)
        vm.BatchSize = 2;
        await vm.RunBatchUntranslatedCommand.ExecuteAsync(null);

        Assert.Equal(2, fake.BatchRequests.Count);
        Assert.Equal(2, fake.BatchRequests[0].Chapters.Count);
        Assert.Single(fake.BatchRequests[1].Chapters);
        Assert.All(fake.BatchRequests, req =>
        {
            Assert.Equal("hachimi40", req.Model);
            Assert.Equal("fp32", req.Dtype);
        });
        Assert.All(book.Chapters, ch => Assert.Equal(ChapterStatus.Translated, ch.Status));
        Assert.Equal(100, vm.BatchProgressPercent);
        Assert.False(vm.IsBatchRunning);
    }

    [Fact]
    public async Task UnsupportedLanguagePair_SetsWarningAndBlocksTranslation()
    {
        var fake = new FakeSidecarClient
        {
            ModelsResponse = new ModelsResultDto(
            [
                new ModelInfoDto("hachimi60", "int8", "HachimiMT-60 INT8", Available: true, Loaded: false, [new LanguagePairDto("zh", "vi")]),
            ]),
        };
        var vm = new MainViewModel(fake);
        var book = CreateTestBookWithChapters(1);
        vm.Books.Add(book);
        vm.ActiveBook = book;
        await vm.LoadModelsCommand.ExecuteAsync(null);

        vm.SelectedSrcLangIndex = 1; // en
        vm.SelectedTgtLangIndex = 2; // zh

        Assert.True(vm.IsLanguagePairUnsupported);
        Assert.Contains("zh→vi", vm.UnsupportedLanguagePairWarning, StringComparison.Ordinal);

        await vm.TranslateSingleChapterCommand.ExecuteAsync(null);
        Assert.Null(fake.LastTranslateRequest);
        Assert.Equal(vm.UnsupportedLanguagePairWarning, vm.ToastMessage);
    }

    [Fact]
    public async Task UpdateFlow_CheckDownloadAndApply_UpdatesStateAndVersionDisplay()
    {
        var fakeUpdates = new FakeUpdateService
        {
            CheckResult = new UpdateCheckResult(
                IsUpdateAvailable: true,
                CurrentVersion: new ReleaseVersion(1, 0, 0),
                LatestRelease: new UpdateReleaseInfo(
                    TagName: "desktop-v1.2.0",
                    Version: new ReleaseVersion(1, 2, 0),
                    ReleasePageUrl: new Uri("https://example.com/release"),
                    PackageDownloadUrl: new Uri("https://example.com/app.zip"),
                    PackageAssetName: "app.zip",
                    ChecksumsDownloadUrl: null)),
            DownloadPath = "/tmp/novelforge-update.zip",
        };
        var vm = new MainViewModel(fakeUpdates);

        Assert.Equal("v1.0.0", vm.AppVersionDisplay);
        Assert.False(vm.IsUpdateAvailable);
        Assert.False(vm.IsUpdateReadyToApply);

        await vm.CheckForUpdatesCommand.ExecuteAsync(null);
        Assert.True(vm.IsUpdateAvailable);
        Assert.True(vm.CanDownloadUpdate);
        Assert.Contains("v1.2.0", vm.UpdateStatusText, StringComparison.Ordinal);

        await vm.DownloadUpdateCommand.ExecuteAsync(null);
        Assert.True(vm.IsUpdateReadyToApply);
        Assert.Equal(100, vm.UpdateDownloadPercent);
        Assert.False(vm.CanDownloadUpdate);

        vm.ApplyUpdateAndRestartCommand.Execute(null);
        Assert.Equal("/tmp/novelforge-update.zip", fakeUpdates.AppliedPackagePath);
    }

    [Fact]
    public async Task UpdateFlow_WhenAlreadyLatest_ReportsUpToDate()
    {
        var fakeUpdates = new FakeUpdateService
        {
            CheckResult = new UpdateCheckResult(
                IsUpdateAvailable: false,
                CurrentVersion: new ReleaseVersion(1, 0, 0),
                LatestRelease: null),
        };
        var vm = new MainViewModel(fakeUpdates);

        await vm.CheckForUpdatesCommand.ExecuteAsync(null);

        Assert.False(vm.IsUpdateAvailable);
        Assert.False(vm.CanDownloadUpdate);
        Assert.Equal(vm.Loc.UpdateUpToDate, vm.UpdateStatusText);
    }

    private sealed class FakeUpdateService : IUpdateService
    {
        public ReleaseVersion CurrentVersion { get; } = new(1, 0, 0);

        public string CurrentVersionDisplay => $"v{CurrentVersion}";

        public UpdateCheckResult CheckResult { get; set; } = new(false, new ReleaseVersion(1, 0, 0), null);

        public string DownloadPath { get; set; } = "/tmp/update.zip";

        public string? AppliedPackagePath { get; private set; }

        public Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CheckResult);

        public Task<string> DownloadUpdatePackageAsync(
            UpdateReleaseInfo release,
            IProgress<double>? progress = null,
            CancellationToken cancellationToken = default)
        {
            progress?.Report(50);
            progress?.Report(100);
            return Task.FromResult(DownloadPath);
        }

        public bool TryLaunchUpdaterAndApply(string packagePath, out string errorMessage)
        {
            AppliedPackagePath = packagePath;
            errorMessage = string.Empty;
            return true;
        }

        public void Dispose()
        {
        }
    }

    private static BookProject CreateTestBookWithChapters(int chapterCount)
    {
        var vol = new VolumeItem("v1", "Tập 1");
        var chapters = new ObservableCollection<ChapterItem>();
        for (int i = 1; i <= chapterCount; i++)
        {
            chapters.Add(new ChapterItem(
                id: $"c{i}",
                volumeId: "v1",
                isSelected: true,
                status: ChapterStatus.Untranslated,
                origTitle: $"标题{i}",
                origContent: $"内容{i}",
                transTitle: string.Empty,
                transContent: string.Empty));
        }

        return new BookProject(
            id: "b-test",
            title: "Test Book",
            author: "Author",
            language: "zh",
            tags: string.Empty,
            description: string.Empty,
            sourceFile: "test.epub",
            updatedDisplay: "30/12/2026 12:00",
            updatedTimestamp: 1,
            displayChapterCount: chapterCount,
            hasCover: false,
            coverBitmap: null,
            volumes: [vol],
            chapters: chapters,
            activeChapterId: "c1");
    }

    private sealed class FakeSidecarClient : ISidecarClient
    {
        public bool IsRunning => false;

        public string? ExecutablePath { get; set; }

        public HealthResultDto HealthResponse { get; set; } = new(true, "hachimi60", "fp32", [], []);

        public ModelsResultDto ModelsResponse { get; set; } = new([]);

        public DownloadModelResultDto DownloadResult { get; set; } = new("hachimi60", "int8", "/fake", 0, 7);

        public Exception? ErrorToThrow { get; set; }

        public TranslateParamsDto? LastTranslateRequest { get; private set; }

        public List<BatchTranslateParamsDto> BatchRequests { get; } = [];

#pragma warning disable CS0067
        public event EventHandler<SidecarEvent>? EventReceived;
#pragma warning restore CS0067

        public Task<HealthResultDto> GetHealthAsync(CancellationToken cancellationToken = default) =>
            ErrorToThrow is not null
                ? Task.FromException<HealthResultDto>(ErrorToThrow)
                : Task.FromResult(HealthResponse);

        public Task<ModelsResultDto> GetModelsAsync(CancellationToken cancellationToken = default) =>
            ErrorToThrow is not null
                ? Task.FromException<ModelsResultDto>(ErrorToThrow)
                : Task.FromResult(ModelsResponse);

        public Task<DictionaryStatusResultDto> GetDictionaryStatusAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new DictionaryStatusResultDto(false, 0, []));

        public Task<TranslateResultDto> TranslateAsync(TranslateParamsDto request, CancellationToken cancellationToken = default)
        {
            if (ErrorToThrow is not null)
                return Task.FromException<TranslateResultDto>(ErrorToThrow);

            LastTranslateRequest = request;
            return Task.FromResult(new TranslateResultDto(
                request.Model ?? "hachimi60",
                $"VI:{request.Text}",
                12,
                request.Title is null ? null : $"VI:{request.Title}"));
        }

        public Task<BatchTranslateResultDto> TranslateBatchAsync(BatchTranslateParamsDto request, CancellationToken cancellationToken = default)
        {
            if (ErrorToThrow is not null)
                return Task.FromException<BatchTranslateResultDto>(ErrorToThrow);

            BatchRequests.Add(request);
            var results = request.Chapters
                .Select(ch => new ChapterResponseDto(
                    ch.Id,
                    ch.Title is null ? null : $"VI:{ch.Title}",
                    $"VI:{ch.Text}"))
                .ToList();

            return Task.FromResult(new BatchTranslateResultDto(request.Model ?? "hachimi60", results, 25));
        }

        public Task<DownloadModelResultDto> DownloadModelAsync(
            DownloadModelParamsDto request,
            IProgress<DownloadProgressEventDto>? progress = null,
            CancellationToken cancellationToken = default)
        {
            if (ErrorToThrow is not null)
                return Task.FromException<DownloadModelResultDto>(ErrorToThrow);

            progress?.Report(new DownloadProgressEventDto(
                Model: request.Model ?? "hachimi60",
                Dtype: request.Dtype ?? "int8",
                File: "encoder_model.onnx",
                FileIndex: 1,
                FileCount: 7,
                DownloadedBytes: 100,
                TotalBytes: 200,
                Percent: 50));

            return Task.FromResult(DownloadResult);
        }

        public Task ShutdownAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
