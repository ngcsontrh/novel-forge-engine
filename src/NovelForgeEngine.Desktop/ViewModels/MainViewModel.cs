using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovelForgeEngine.Desktop.Services.Sidecar;

namespace NovelForgeEngine.Desktop.ViewModels;

/// <summary>
/// Main window ViewModel for interacting with the <c>NovelForgeEngine.Cli</c> sidecar.
/// </summary>
internal sealed partial class MainViewModel : ViewModelBase
{
    private readonly ISidecarClient? _sidecarClient;

    /// <summary>
    /// Initializes a new design-time instance of <see cref="MainViewModel"/>.
    /// </summary>
    public MainViewModel()
    {
    }

    /// <summary>
    /// Initializes a new runtime instance of <see cref="MainViewModel"/>.
    /// </summary>
    /// <param name="sidecarClient">Injected stdio sidecar client.</param>
    public MainViewModel(ISidecarClient sidecarClient)
    {
        ArgumentNullException.ThrowIfNull(sidecarClient);
        _sidecarClient = sidecarClient;
    }

    /// <summary>
    /// Gets or sets the current sidecar connection status summary.
    /// </summary>
    [ObservableProperty]
    public partial string StatusText { get; set; } = "Sidecar idle — click Check Health to start CLI.";

    /// <summary>
    /// Gets or sets the resolved sidecar executable path or error details.
    /// </summary>
    [ObservableProperty]
    public partial string DetailText { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether a sidecar request is currently running.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckHealthCommand))]
    [NotifyCanExecuteChangedFor(nameof(LoadModelsCommand))]
    public partial bool IsBusy { get; set; }

    /// <summary>
    /// Gets the collection of model descriptions reported by the sidecar.
    /// </summary>
    public ObservableCollection<string> Models { get; } = [];

    private bool CanExecuteSidecarCommand() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanExecuteSidecarCommand))]
    private async Task CheckHealthAsync(CancellationToken cancellationToken)
    {
        if (_sidecarClient is null)
            return;

        IsBusy = true;
        try
        {
            var health = await _sidecarClient.GetHealthAsync(cancellationToken);
            StatusText = health.Ok
                ? $"Healthy · default={health.DefaultModel} ({health.DefaultDtype}) · loaded={health.InferenceLoadedModels.Count}"
                : "Sidecar reported unhealthy";
            DetailText = _sidecarClient.ExecutablePath ?? string.Empty;
            UpdateModelsList(health.Models);
        }
        catch (Exception ex) when (ex is SidecarException or OperationCanceledException)
        {
            StatusText = ex is OperationCanceledException
                ? "Health check cancelled."
                : $"Error: {ex.Message}";
            DetailText = _sidecarClient.ExecutablePath ?? string.Empty;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanExecuteSidecarCommand))]
    private async Task LoadModelsAsync(CancellationToken cancellationToken)
    {
        if (_sidecarClient is null)
            return;

        IsBusy = true;
        try
        {
            var result = await _sidecarClient.GetModelsAsync(cancellationToken);
            UpdateModelsList(result.Models);
            StatusText = $"Loaded {result.Models.Count} model entries.";
            DetailText = _sidecarClient.ExecutablePath ?? string.Empty;
        }
        catch (Exception ex) when (ex is SidecarException or OperationCanceledException)
        {
            StatusText = ex is OperationCanceledException
                ? "Model query cancelled."
                : $"Error: {ex.Message}";
            DetailText = _sidecarClient.ExecutablePath ?? string.Empty;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void UpdateModelsList(IReadOnlyList<ModelInfoDto> models)
    {
        Models.Clear();
        foreach (var model in models)
        {
            string availability = model.Available ? "available" : "missing";
            string loaded = model.Loaded ? ", loaded" : string.Empty;
            Models.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{model.Id} ({model.Dtype}) — {model.Name} [{availability}{loaded}]"));
        }
    }
}
