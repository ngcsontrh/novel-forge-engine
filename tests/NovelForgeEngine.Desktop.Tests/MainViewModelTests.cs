using NovelForgeEngine.Desktop.Services.Sidecar;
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

    private sealed class FakeSidecarClient : ISidecarClient
    {
        public bool IsRunning => false;

        public string? ExecutablePath { get; set; }

        public HealthResultDto HealthResponse { get; set; } = new(true, "hachimi60", "fp32", [], []);

        public ModelsResultDto ModelsResponse { get; set; } = new([]);

        public Exception? ErrorToThrow { get; set; }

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

        public Task<TranslateResultDto> TranslateAsync(TranslateParamsDto request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<BatchTranslateResultDto> TranslateBatchAsync(BatchTranslateParamsDto request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<DownloadModelResultDto> DownloadModelAsync(
            DownloadModelParamsDto request,
            IProgress<DownloadProgressEventDto>? progress = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task ShutdownAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
