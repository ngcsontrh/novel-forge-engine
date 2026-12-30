using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Mock;
using NovelForgeEngine.Desktop.Services.Sidecar;

namespace NovelForgeEngine.Desktop.ViewModels;

/// <summary>
/// Main window ViewModel managing the Fluent 2 shell, navigation, theme, dialogs, toast,
/// and sidecar integration with <c>NovelForgeEngine.Cli</c>.
/// Domain state is organized across partial files (<c>Library</c>, <c>Workspace</c>, <c>Dictionary</c>, <c>Tools</c>).
/// </summary>
internal sealed partial class MainViewModel : ViewModelBase
{
    private readonly ISidecarClient? _sidecarClient;
    private bool _suppressBookSync;
    private bool _suppressMetaDirty;
    private bool _suppressEditorDirty;
    private Action? _pendingConfirmAction;
    private CancellationTokenSource? _toastCts;

    /// <summary>
    /// Initializes a new design-time instance of <see cref="MainViewModel"/>.
    /// </summary>
    public MainViewModel()
    {
        InitializeMockWorkspace();
    }

    /// <summary>
    /// Initializes a new runtime instance of <see cref="MainViewModel"/>.
    /// </summary>
    /// <param name="sidecarClient">Injected stdio sidecar client.</param>
    public MainViewModel(ISidecarClient sidecarClient)
    {
        ArgumentNullException.ThrowIfNull(sidecarClient);
        _sidecarClient = sidecarClient;
        InitializeMockWorkspace();
    }

    // ===== SIDECAR CONTRACT (preserved for existing tests) =====

    /// <summary>Gets or sets the current status bar message or sidecar health summary.</summary>
    [ObservableProperty]
    public partial string StatusText { get; set; } = "Sẵn sàng";

    /// <summary>Gets or sets the resolved sidecar executable path or error details.</summary>
    [ObservableProperty]
    public partial string DetailText { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether a sidecar request is currently running.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckHealthCommand))]
    [NotifyCanExecuteChangedFor(nameof(LoadModelsCommand))]
    public partial bool IsBusy { get; set; }

    /// <summary>Gets the collection of model descriptions reported by the sidecar.</summary>
    public ObservableCollection<string> Models { get; } = [];

    // ===== NAVIGATION =====

    /// <summary>Gets or sets the currently active navigation destination.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsImportPage))]
    [NotifyPropertyChangedFor(nameof(IsWorkspacePage))]
    [NotifyPropertyChangedFor(nameof(IsTranslationPage))]
    [NotifyPropertyChangedFor(nameof(IsExportPage))]
    [NotifyPropertyChangedFor(nameof(IsHistoryPage))]
    [NotifyPropertyChangedFor(nameof(IsSettingsPage))]
    public partial NavPage SelectedPage { get; set; } = NavPage.Workspace;

    /// <summary>Gets or sets a value indicating whether the left navigation pane is collapsed.</summary>
    [ObservableProperty]
    public partial bool IsNavCollapsed { get; set; }

    /// <summary>Gets a value indicating whether the Import &amp; Library page is active.</summary>
    public bool IsImportPage => SelectedPage == NavPage.Import;

    /// <summary>Gets a value indicating whether the unified Workspace page is active.</summary>
    public bool IsWorkspacePage => SelectedPage == NavPage.Workspace;

    /// <summary>Gets a value indicating whether the AI Translation page is active.</summary>
    public bool IsTranslationPage => SelectedPage == NavPage.Translation;

    /// <summary>Gets a value indicating whether the Export page is active.</summary>
    public bool IsExportPage => SelectedPage == NavPage.Export;

    /// <summary>Gets a value indicating whether the History page is active.</summary>
    public bool IsHistoryPage => SelectedPage == NavPage.History;

    /// <summary>Gets a value indicating whether the Settings page is active.</summary>
    public bool IsSettingsPage => SelectedPage == NavPage.Settings;

    // ===== THEME & LANGUAGE =====

    /// <summary>Gets or sets a value indicating whether the Dark Fluent theme is active.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThemeToggleLabel))]
    public partial bool IsDarkTheme { get; set; }

    /// <summary>Gets the label for the title bar theme toggle button.</summary>
    public string ThemeToggleLabel => IsDarkTheme ? "Sáng" : "Tối";

    /// <summary>Gets or sets the theme dropdown index (<c>0</c> = Light, <c>1</c> = Dark).</summary>
    [ObservableProperty]
    public partial int SelectedThemeIndex { get; set; }

    /// <summary>Gets or sets the UI language dropdown index.</summary>
    [ObservableProperty]
    public partial int SelectedLanguageIndex { get; set; }

    // ===== DIRTY STATE =====

    /// <summary>Gets or sets a value indicating whether there are unsaved changes in the active edition.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditionStateText))]
    public partial bool IsDirty { get; set; }

    /// <summary>Gets the edition save state label for the library overview tile.</summary>
    public string EditionStateText => IsDirty ? "Có thay đổi chưa lưu" : "Đã lưu cục bộ";

    // ===== CONFIRM DIALOG & TOAST =====

    /// <summary>Gets or sets a value indicating whether the confirmation modal dialog is open.</summary>
    [ObservableProperty]
    public partial bool IsConfirmDialogOpen { get; set; }

    /// <summary>Gets or sets the confirmation dialog heading.</summary>
    [ObservableProperty]
    public partial string ConfirmDialogTitle { get; set; } = "Xác nhận";

    /// <summary>Gets or sets the confirmation dialog body text.</summary>
    [ObservableProperty]
    public partial string ConfirmDialogMessage { get; set; } = string.Empty;

    /// <summary>Gets or sets the confirmation dialog primary button text.</summary>
    [ObservableProperty]
    public partial string ConfirmDialogOkLabel { get; set; } = "Đồng ý";

    /// <summary>Gets or sets a value indicating whether the toast banner is visible.</summary>
    [ObservableProperty]
    public partial bool IsToastVisible { get; set; }

    /// <summary>Gets or sets the toast notification message.</summary>
    [ObservableProperty]
    public partial string ToastMessage { get; set; } = string.Empty;

    // ===== PARTIAL CHANGE HOOKS =====

    partial void OnSelectedThemeIndexChanged(int value)
    {
        bool wantDark = value == 1;
        if (IsDarkTheme != wantDark)
            ApplyTheme(wantDark);
    }

    partial void OnSelectedLanguageIndexChanged(int value)
    {
        string lang = value switch
        {
            1 => "English",
            2 => "简体中文",
            _ => "Tiếng Việt",
        };
        ShowToast($"Đã chọn ngôn ngữ hiển thị: {lang} (bản mẫu giữ Tiếng Việt).");
    }

    partial void OnSelectedPageChanged(NavPage value)
    {
        if (value == NavPage.Workspace && ActiveChapter is not null)
            RebuildChapterTree();
        if (value == NavPage.Export)
            UpdateExportSummary();
    }

    // ===== SIDECAR COMMANDS =====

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

    // ===== SHELL COMMANDS =====

    [RelayCommand]
    private void Navigate(NavPage page) => SelectedPage = page;

    [RelayCommand]
    private void ToggleNav() => IsNavCollapsed = !IsNavCollapsed;

    [RelayCommand]
    private void ToggleTheme() => ApplyTheme(!IsDarkTheme);

    [RelayCommand]
    private void GoToTranslation() => SelectedPage = NavPage.Translation;

    [RelayCommand]
    private void SaveEdition()
    {
        SetDirty(false, "Đã lưu bản biên tập. Sẵn sàng xuất EPUB hoặc ZIP.");
        int selected = ActiveBook?.Chapters.Count(c => c.IsSelected) ?? 0;
        HistoryEntries.Insert(0, MockNovelData.CreateHistorySnapshot(ActiveBook?.Title, selected));
        ShowToast("Đã hoàn tất biên tập và lưu vào Lịch sử.");
    }

    [RelayCommand]
    private void ConfirmOk()
    {
        IsConfirmDialogOpen = false;
        var action = _pendingConfirmAction;
        _pendingConfirmAction = null;
        action?.Invoke();
    }

    [RelayCommand]
    private void ConfirmCancel()
    {
        IsConfirmDialogOpen = false;
        _pendingConfirmAction = null;
    }

    /// <summary>
    /// Displays a transient Fluent toast message in the bottom-right corner.
    /// </summary>
    /// <param name="message">Toast text.</param>
    public void ShowToast(string message)
    {
        ToastMessage = message;
        IsToastVisible = true;
        _toastCts?.Cancel();
        _toastCts?.Dispose();
        var cts = new CancellationTokenSource();
        _toastCts = cts;
        _ = HideToastLaterAsync(cts.Token);
    }

    // ===== SHARED HELPERS =====

    private void InitializeMockWorkspace()
    {
        foreach (var book in MockNovelData.CreateInitialBooks())
            Books.Add(book);

        foreach (var hist in MockNovelData.CreateInitialHistory())
            HistoryEntries.Add(hist);

        foreach (var log in MockNovelData.CreateInitialLogs())
            TranslationLogs.Add(log);

        if (Books.Count > 0)
            SwitchToBook(Books[0], notifyToast: false);

        RebuildLibraryFilter();
    }

    private void SetDirty(bool isDirty, string? statusMessage = null)
    {
        IsDirty = isDirty;
        if (statusMessage is not null)
            StatusText = statusMessage;
    }

    private void ApplyTheme(bool dark)
    {
        IsDarkTheme = dark;
        SelectedThemeIndex = dark ? 1 : 0;
        if (Application.Current is not null)
            Application.Current.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
    }

    private void OpenConfirmDialog(string title, string message, string okLabel, Action onConfirm)
    {
        ConfirmDialogTitle = title;
        ConfirmDialogMessage = message;
        ConfirmDialogOkLabel = okLabel;
        _pendingConfirmAction = onConfirm;
        IsConfirmDialogOpen = true;
    }

    private async Task HideToastLaterAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(2600, cancellationToken);
            IsToastVisible = false;
        }
        catch (OperationCanceledException)
        {
            // Replaced by a newer toast.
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
