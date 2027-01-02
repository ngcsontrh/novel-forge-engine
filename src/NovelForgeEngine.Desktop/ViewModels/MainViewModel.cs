using System.Collections.ObjectModel;
using System.Globalization;
using System.Reflection;
using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovelForgeEngine.Desktop.Data;
using NovelForgeEngine.Desktop.Data.Repositories;
using NovelForgeEngine.Desktop.Localization;
using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Dictionary;
using NovelForgeEngine.Desktop.Services.Export;
using NovelForgeEngine.Desktop.Services.Import;
using NovelForgeEngine.Desktop.Services.Sidecar;
using NovelForgeEngine.Desktop.Services.Updates;

namespace NovelForgeEngine.Desktop.ViewModels;

/// <summary>
/// Main window ViewModel managing the Fluent 2 shell, navigation, theme, dialogs, toast,
/// and sidecar integration with <c>NovelForgeEngine.Cli</c>.
/// Domain state is organized across partial files (<c>Library</c>, <c>Workspace</c>, <c>Dictionary</c>, <c>Tools</c>).
/// </summary>
internal sealed partial class MainViewModel : ViewModelBase
{
    private readonly ISidecarClient? _sidecarClient;
    private readonly IEbookImportService _ebookImportService;
    private readonly IEbookExportService _ebookExportService;
    private readonly IBookRepository? _bookRepository;
    private readonly IChapterRepository? _chapterRepository;
    private readonly IDictionaryRepository? _dictionaryRepository;
    private readonly IHistoryRepository? _historyRepository;
    private readonly IDictionaryFileExporter? _dictionaryFileExporter;
    private readonly ISettingsRepository? _settingsRepository;
    private readonly IUpdateService? _updateService;
    private readonly Dictionary<string, byte[]> _inMemoryHistorySnapshots = new(StringComparer.Ordinal);
    private readonly List<ModelInfoDto> _discoveredModels = [];
    private bool _suppressBookSync;
    private bool _suppressMetaDirty;
    private bool _suppressEditorDirty;
    private bool _suppressSettingsSave;
    private bool _hasCheckedEngineOnce;
    private Action? _pendingConfirmAction;
    private CancellationTokenSource? _toastCts;
    private CancellationTokenSource? _settingsAutoSaveCts;
    private string? _preferredModelKey;

    /// <summary>
    /// Initializes a new design-time instance of <see cref="MainViewModel"/>.
    /// </summary>
    public MainViewModel()
    {
        _ebookImportService = new EbookImportService();
        _ebookExportService = new EbookExportService();
        InitializeEmptyWorkspace();
    }

    /// <summary>
    /// Initializes a new runtime instance of <see cref="MainViewModel"/> with sidecar only (no persistence).
    /// </summary>
    /// <param name="sidecarClient">Injected stdio sidecar client.</param>
    public MainViewModel(ISidecarClient sidecarClient)
    {
        ArgumentNullException.ThrowIfNull(sidecarClient);
        _sidecarClient = sidecarClient;
        _ebookImportService = new EbookImportService();
        _ebookExportService = new EbookExportService();
        InitializeEmptyWorkspace();
    }

    /// <summary>
    /// Initializes a new runtime instance of <see cref="MainViewModel"/> backed by SQLite repositories.
    /// </summary>
    /// <param name="sidecarClient">Injected stdio sidecar client.</param>
    /// <param name="ebookImportService">Injected multi-format ebook import service.</param>
    /// <param name="ebookExportService">Injected EPUB 3 and ZIP export service.</param>
    /// <param name="bookRepository">Injected book repository.</param>
    /// <param name="chapterRepository">Injected chapter repository.</param>
    /// <param name="dictionaryRepository">Injected dictionary repository.</param>
    /// <param name="historyRepository">Injected history repository.</param>
    /// <param name="dictionaryFileExporter">Injected CLI <c>Names_*.txt</c> dictionary exporter.</param>
    /// <param name="settingsRepository">Injected application settings repository.</param>
    /// <param name="updateService">Optional application update service.</param>
    public MainViewModel(
        ISidecarClient sidecarClient,
        IEbookImportService ebookImportService,
        IEbookExportService ebookExportService,
        IBookRepository bookRepository,
        IChapterRepository chapterRepository,
        IDictionaryRepository dictionaryRepository,
        IHistoryRepository historyRepository,
        IDictionaryFileExporter dictionaryFileExporter,
        ISettingsRepository settingsRepository,
        IUpdateService? updateService = null)
    {
        ArgumentNullException.ThrowIfNull(sidecarClient);
        ArgumentNullException.ThrowIfNull(ebookImportService);
        ArgumentNullException.ThrowIfNull(ebookExportService);
        ArgumentNullException.ThrowIfNull(bookRepository);
        ArgumentNullException.ThrowIfNull(chapterRepository);
        ArgumentNullException.ThrowIfNull(dictionaryRepository);
        ArgumentNullException.ThrowIfNull(historyRepository);
        ArgumentNullException.ThrowIfNull(dictionaryFileExporter);
        ArgumentNullException.ThrowIfNull(settingsRepository);
        _sidecarClient = sidecarClient;
        _ebookImportService = ebookImportService;
        _ebookExportService = ebookExportService;
        _bookRepository = bookRepository;
        _chapterRepository = chapterRepository;
        _dictionaryRepository = dictionaryRepository;
        _historyRepository = historyRepository;
        _dictionaryFileExporter = dictionaryFileExporter;
        _settingsRepository = settingsRepository;
        _updateService = updateService;
        InitializeEmptyWorkspace();
    }

    /// <summary>
    /// Initializes a new instance of <see cref="MainViewModel"/> with only an update service (for unit tests).
    /// </summary>
    /// <param name="updateService">Injected update service.</param>
    internal MainViewModel(IUpdateService updateService)
    {
        ArgumentNullException.ThrowIfNull(updateService);
        _updateService = updateService;
        _ebookImportService = new EbookImportService();
        _ebookExportService = new EbookExportService();
        InitializeEmptyWorkspace();
    }

    /// <summary>
    /// Initializes a new instance of <see cref="MainViewModel"/> with ebook import and SQLite repositories (no sidecar).
    /// </summary>
    /// <param name="ebookImportService">Injected multi-format ebook import service.</param>
    /// <param name="bookRepository">Injected book repository.</param>
    /// <param name="chapterRepository">Injected chapter repository.</param>
    /// <param name="dictionaryRepository">Injected dictionary repository.</param>
    /// <param name="historyRepository">Injected history repository.</param>
    /// <param name="dictionaryFileExporter">Optional CLI <c>Names_*.txt</c> dictionary exporter.</param>
    /// <param name="settingsRepository">Optional application settings repository.</param>
    /// <param name="ebookExportService">Optional EPUB 3 and ZIP export service.</param>
    internal MainViewModel(
        IEbookImportService ebookImportService,
        IBookRepository bookRepository,
        IChapterRepository chapterRepository,
        IDictionaryRepository dictionaryRepository,
        IHistoryRepository historyRepository,
        IDictionaryFileExporter? dictionaryFileExporter = null,
        ISettingsRepository? settingsRepository = null,
        IEbookExportService? ebookExportService = null)
    {
        ArgumentNullException.ThrowIfNull(ebookImportService);
        ArgumentNullException.ThrowIfNull(bookRepository);
        ArgumentNullException.ThrowIfNull(chapterRepository);
        ArgumentNullException.ThrowIfNull(dictionaryRepository);
        ArgumentNullException.ThrowIfNull(historyRepository);
        _ebookImportService = ebookImportService;
        _ebookExportService = ebookExportService ?? new EbookExportService();
        _bookRepository = bookRepository;
        _chapterRepository = chapterRepository;
        _dictionaryRepository = dictionaryRepository;
        _historyRepository = historyRepository;
        _dictionaryFileExporter = dictionaryFileExporter;
        _settingsRepository = settingsRepository;
        InitializeEmptyWorkspace();
    }

    /// <summary>Gets the current Desktop application version string (e.g. <c>v1.0.0</c>).</summary>
    public string AppVersionDisplay => _updateService?.CurrentVersionDisplay ?? ResolveFallbackAppVersion();

    private static string ResolveFallbackAppVersion()
    {
        var assembly = typeof(MainViewModel).Assembly;
        string? infoVersion = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;
        if (ReleaseVersion.TryParse(infoVersion, out var parsed))
            return $"v{parsed}";

        var asmVersion = assembly.GetName().Version;
        return asmVersion is not null
            ? $"v{asmVersion.Major}.{asmVersion.Minor}.{Math.Max(0, asmVersion.Build)}"
            : "v0.0.0";
    }

    // ===== SIDECAR CONTRACT (preserved for existing tests) =====

    /// <summary>Gets or sets the current status bar message or sidecar health summary.</summary>
    [ObservableProperty]
    public partial string StatusText { get; set; } = string.Empty;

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

    // ===== LOCALIZATION & THEME =====

    /// <summary>Gets the per-instance localized UI strings bound by AXAML views.</summary>
    public AppStrings Loc { get; } = new();

    /// <summary>Gets or sets a value indicating whether the Dark Fluent theme is active.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThemeToggleLabel))]
    public partial bool IsDarkTheme { get; set; }

    /// <summary>Gets the label for the title bar theme toggle button.</summary>
    public string ThemeToggleLabel => IsDarkTheme ? Loc.ThemeLightShort : Loc.ThemeDarkShort;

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
    public string EditionStateText => IsDirty ? Loc.EditionDirty : Loc.EditionSaved;

    // ===== CONFIRM DIALOG & TOAST =====

    /// <summary>Gets or sets a value indicating whether the confirmation modal dialog is open.</summary>
    [ObservableProperty]
    public partial bool IsConfirmDialogOpen { get; set; }

    /// <summary>Gets or sets the confirmation dialog heading.</summary>
    [ObservableProperty]
    public partial string ConfirmDialogTitle { get; set; } = string.Empty;

    /// <summary>Gets or sets the confirmation dialog body text.</summary>
    [ObservableProperty]
    public partial string ConfirmDialogMessage { get; set; } = string.Empty;

    /// <summary>Gets or sets the confirmation dialog primary button text.</summary>
    [ObservableProperty]
    public partial string ConfirmDialogOkLabel { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the confirmation action is destructive (red button).</summary>
    [ObservableProperty]
    public partial bool IsConfirmDialogDanger { get; set; }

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
        ScheduleSettingsAutoSave();
    }

    partial void OnSelectedLanguageIndexChanged(int value)
    {
        Loc.SetLanguage(value);
        RefreshLocalizedDynamicStrings();

        if (!_suppressSettingsSave)
        {
            string lang = value switch
            {
                1 => "English",
                2 => "简体中文",
                _ => "Tiếng Việt",
            };
            ShowToast(Loc.FormatLanguageChanged(lang));
        }

        ScheduleSettingsAutoSave();
    }

    partial void OnIsNavCollapsedChanged(bool value) => ScheduleSettingsAutoSave();

    partial void OnSelectedPageChanged(NavPage value)
    {
        if (value == NavPage.Export)
            UpdateExportSummary();
        if (value == NavPage.Translation && _sidecarClient is not null && !_hasCheckedEngineOnce)
        {
            _hasCheckedEngineOnce = true;
            _ = CheckEngineUiAsync();
        }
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
    private async Task SaveEditionAsync()
    {
        if (ActiveBook is null)
        {
            ShowToast(Loc.ToastNoBookToSave);
            return;
        }

        CancelPendingMetadataAutoSave();
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        ActiveBook.UpdatedTimestamp = now;
        ActiveBook.UpdatedDisplay = SqliteNovelDbContextFactory.FormatTimestamp(now);
        int selected = ActiveBook.Chapters.Count(c => c.IsSelected);
        string ext = Path.GetExtension(ActiveBook.SourceFile).TrimStart('.').ToUpperInvariant();
        string source = string.IsNullOrWhiteSpace(ext) ? "EPUB" : ext;
        var snapshot = new HistoryEntry(
            Id: "h" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture),
            Title: $"{ActiveBook.Title} — {DateTime.Now.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture)}",
            Source: source,
            Chapters: selected,
            Date: SqliteNovelDbContextFactory.FormatTimestamp(now),
            BookId: ActiveBook.Id);

        try
        {
            await CommitActiveChapterIfModifiedAsync();
            byte[] snapshotData = CreateBookSnapshotBytes(ActiveBook);
            if (_bookRepository is not null)
                await _bookRepository.UpdateMetadataAsync(ActiveBook);
            if (_historyRepository is not null)
                await _historyRepository.AddAsync(ActiveBook.Id, snapshot, now, snapshotData);

            _inMemoryHistorySnapshots[snapshot.Id] = snapshotData;
            HistoryEntries.Insert(0, snapshot);
            RebuildLibraryFilter();
            EditorDirtyText = Loc.EditorSaved;
            SetDirty(false, Loc.ToastSaved);
            ShowToast(Loc.ToastSaved);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            StatusText = Loc.FormatSaveSqliteErrorStatus(ex.Message);
            ShowToast(Loc.FormatSaveErrorToast(ex.Message));
        }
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

    /// <summary>
    /// Loads persisted books and edition history from the SQLite repository.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task LoadLibraryAsync(CancellationToken cancellationToken = default)
    {
        if (_bookRepository is null || _historyRepository is null)
            return;

        try
        {
            AppSettings? loadedSettings = _settingsRepository is not null
                ? await _settingsRepository.LoadAsync(cancellationToken)
                : null;
            if (loadedSettings is not null)
                ApplyLoadedSettings(loadedSettings);

            var books = await _bookRepository.LoadAllAsync(cancellationToken);
            var history = await _historyRepository.LoadAllAsync(cancellationToken);

            Books.Clear();
            foreach (var book in books)
                Books.Add(book);

            HistoryEntries.Clear();
            foreach (var item in history)
                HistoryEntries.Add(item);

            if (Books.Count > 0)
            {
                var target = loadedSettings?.LastActiveBookId is not null
                    ? Books.FirstOrDefault(b => b.Id == loadedSettings.LastActiveBookId) ?? Books[0]
                    : Books[0];
                _suppressSettingsSave = true;
                try
                {
                    SwitchToBook(target, notifyToast: false);
                }
                finally
                {
                    _suppressSettingsSave = false;
                }

                SelectedPage = NavPage.Workspace;
                StatusText = Loc.FormatLoadedBooksStatus(Books.Count);
            }
            else
            {
                ClearActiveBook();
                SelectedPage = NavPage.Import;
                StatusText = Loc.StatusEmptyLibrary;
            }

            RebuildLibraryFilter();
        }
        catch (OperationCanceledException)
        {
            // App shutting down or load cancelled.
        }
        catch (Exception ex)
        {
            StatusText = Loc.FormatLoadSqliteErrorStatus(ex.Message);
            ShowToast(Loc.FormatLoadSqliteErrorToast(ex.Message));
        }
    }

    private void InitializeEmptyWorkspace()
    {
        SelectedPage = NavPage.Import;
        ConfirmDialogTitle = Loc.ConfirmTitle;
        ConfirmDialogOkLabel = Loc.Ok;
        EditorDirtyText = Loc.EditorSynced;
        ClearActiveBook();
        RefreshLocalizedDynamicStrings();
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
        ScheduleSettingsAutoSave();
    }

    internal void ApplyLoadedSettings(AppSettings settings)
    {
        _suppressSettingsSave = true;
        try
        {
            ApplyTheme(settings.IsDarkTheme);
            SelectedLanguageIndex = UiLanguageToIndex(settings.UiLanguage);
            Loc.SetLanguage(SelectedLanguageIndex);
            IsNavCollapsed = settings.IsNavCollapsed;
            EditorFontSize = Math.Clamp(settings.EditorFontSize, 12, 20);
            EditorLineHeightSlider = Math.Clamp(settings.EditorLineHeightSlider, 14, 22);
            BatchSize = Math.Clamp(settings.BatchSize, 1, 10);
            _preferredModelKey = string.IsNullOrWhiteSpace(settings.SelectedModelKey) ? null : settings.SelectedModelKey;
            SelectedSrcLangIndex = SrcLanguageToIndex(settings.SourceLanguage);
            SelectedTgtLangIndex = TgtLanguageToIndex(settings.TargetLanguage);
            EnableT2S = settings.EnableT2S;
            ExportIncludeCover = settings.ExportIncludeCover;
            ExportCompressCover = settings.ExportCompressCover;
            SelectedMaxWidthIndex = MaxWidthToIndex(settings.ExportMaxWidth);
            SelectedJpegQualityIndex = JpegQualityToIndex(settings.ExportJpegQuality);
            SelectedZipCompressionIndex = ZipCompressionToIndex(settings.ExportZipCompressionLevel);
            SelectedSplitModeIndex = SplitModeToIndex(settings.ExportSplitMode);
            ExportSplitValue = Math.Max(1, settings.ExportSplitValue);
            RefreshLocalizedDynamicStrings();
        }
        finally
        {
            _suppressSettingsSave = false;
        }
    }

    private void RefreshLocalizedDynamicStrings()
    {
        foreach (var variant in ModelCatalog)
            variant.ApplyLocalization(Loc);

        OnPropertyChanged(nameof(ThemeToggleLabel));
        OnPropertyChanged(nameof(EditionStateText));
        OnPropertyChanged(nameof(TitleBarBookText));
        OnPropertyChanged(nameof(MetaSourceText));
        OnPropertyChanged(nameof(TocPivotLabel));
        OnPropertyChanged(nameof(BatchTranslateButtonText));
        OnPropertyChanged(nameof(DeleteSelectedChaptersButtonText));
        OnPropertyChanged(nameof(StatusBarEngineText));
        OnPropertyChanged(nameof(BatchSizeText));
        OnPropertyChanged(nameof(EditorStatusLabel));
        OnPropertyChanged(nameof(UnsupportedLanguagePairWarning));

        if (!IsBusy && ActiveBook is null)
            StatusText = Loc.ReadyStatus;
        if (!IsEngineOnline)
            EngineStatusText = _hasCheckedEngineOnce ? Loc.EngineError : Loc.EngineNotChecked;
        else
            EngineStatusText = Loc.EngineReady;

        UpdateStats();
        UpdateExportSummary();
        RebuildDictionaryFilter();
        UpdateEditorCounts();
    }

    private AppSettings BuildCurrentSettings() => new(
        IsDarkTheme: IsDarkTheme,
        UiLanguage: IndexToUiLanguage(SelectedLanguageIndex),
        EditorFontSize: EditorFontSize,
        EditorLineHeightSlider: EditorLineHeightSlider,
        IsNavCollapsed: IsNavCollapsed,
        BatchSize: BatchSize,
        ExportIncludeCover: ExportIncludeCover,
        ExportCompressCover: ExportCompressCover,
        ExportMaxWidth: IndexToMaxWidth(SelectedMaxWidthIndex),
        ExportJpegQuality: IndexToJpegQuality(SelectedJpegQualityIndex),
        ExportZipCompressionLevel: IndexToZipCompression(SelectedZipCompressionIndex),
        ExportSplitMode: IndexToSplitMode(SelectedSplitModeIndex),
        ExportSplitValue: ExportSplitValue,
        LastActiveBookId: ActiveBook?.Id,
        SelectedModelKey: _preferredModelKey,
        SourceLanguage: IndexToSrcLanguage(SelectedSrcLangIndex),
        TargetLanguage: IndexToTgtLanguage(SelectedTgtLangIndex),
        EnableT2S: EnableT2S);

    private static string IndexToUiLanguage(int index) => index switch
    {
        1 => "en",
        2 => "zh",
        _ => "vi",
    };

    private static int UiLanguageToIndex(string code) => code switch
    {
        "en" => 1,
        "zh" => 2,
        _ => 0,
    };

    private static string IndexToSrcLanguage(int index) => index switch
    {
        1 => "en",
        2 => "vi",
        _ => "zh",
    };

    private static int SrcLanguageToIndex(string code) => code switch
    {
        "en" => 1,
        "vi" => 2,
        _ => 0,
    };

    private static string IndexToTgtLanguage(int index) => index switch
    {
        1 => "en",
        2 => "zh",
        _ => "vi",
    };

    private static int TgtLanguageToIndex(string code) => code switch
    {
        "en" => 1,
        "zh" => 2,
        _ => 0,
    };

    private static int IndexToMaxWidth(int index) => index switch
    {
        0 => 400,
        2 => 800,
        3 => 1000,
        _ => 600,
    };

    private static int MaxWidthToIndex(int width) => width switch
    {
        <= 400 => 0,
        <= 600 => 1,
        <= 800 => 2,
        _ => 3,
    };

    private static int IndexToJpegQuality(int index) => index switch
    {
        0 => 55,
        2 => 85,
        _ => 70,
    };

    private static int JpegQualityToIndex(int quality) => quality switch
    {
        <= 55 => 0,
        <= 70 => 1,
        _ => 2,
    };

    private static int IndexToZipCompression(int index) => index switch
    {
        1 => 6,
        2 => 1,
        _ => 9,
    };

    private static int ZipCompressionToIndex(int level) => level switch
    {
        <= 3 => 2,
        <= 7 => 1,
        _ => 0,
    };

    private static string IndexToSplitMode(int index) => index switch
    {
        1 => "chapters",
        2 => "parts",
        _ => "none",
    };

    private static int SplitModeToIndex(string mode) => mode switch
    {
        "chapters" => 1,
        "parts" => 2,
        _ => 0,
    };

    private void ScheduleSettingsAutoSave()
    {
        if (_suppressSettingsSave || _settingsRepository is null)
            return;

        _settingsAutoSaveCts?.Cancel();
        _settingsAutoSaveCts?.Dispose();
        var cts = new CancellationTokenSource();
        _settingsAutoSaveCts = cts;
        _ = RunSettingsAutoSaveAsync(cts.Token);
    }

    private async Task RunSettingsAutoSaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(300, cancellationToken);
            if (_settingsRepository is not null)
                await _settingsRepository.SaveAsync(BuildCurrentSettings(), cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer settings update.
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // Ignore transient shutdown errors.
        }
    }

    private void OpenConfirmDialog(string title, string message, string okLabel, Action onConfirm, bool isDanger = false)
    {
        ConfirmDialogTitle = title;
        ConfirmDialogMessage = message;
        ConfirmDialogOkLabel = okLabel;
        IsConfirmDialogDanger = isDanger;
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

    private static string BuildModelKey(string id, string? dtype) =>
        string.IsNullOrWhiteSpace(dtype) ? id : $"{id}:{dtype}";

    private void UpdateModelsList(IReadOnlyList<ModelInfoDto> models)
    {
        _discoveredModels.Clear();
        Models.Clear();
        AvailableAiModels.Clear();
        int firstAvailableIndex = -1;
        int preferredIndex = -1;
        for (int i = 0; i < models.Count; i++)
        {
            var model = models[i];
            _discoveredModels.Add(model);
            if (firstAvailableIndex < 0 && model.Available)
                firstAvailableIndex = i;
            if (preferredIndex < 0
                && !string.IsNullOrWhiteSpace(_preferredModelKey)
                && string.Equals(BuildModelKey(model.Id, model.Dtype), _preferredModelKey, StringComparison.OrdinalIgnoreCase))
            {
                preferredIndex = i;
            }

            string availability = model.Available ? "available" : "missing";
            string loaded = model.Loaded ? ", loaded" : string.Empty;
            string label = string.Create(
                CultureInfo.InvariantCulture,
                $"{model.Id} ({model.Dtype}) — {model.Name} [{availability}{loaded}]");
            Models.Add(label);
            AvailableAiModels.Add(label);
        }

        if (models.Count > 0)
        {
            int targetIndex = preferredIndex >= 0
                ? preferredIndex
                : (SelectedAiModelIndex >= 0 && SelectedAiModelIndex < models.Count)
                    ? SelectedAiModelIndex
                    : (firstAvailableIndex >= 0 ? firstAvailableIndex : 0);

            bool previousSuppress = _suppressSettingsSave;
            _suppressSettingsSave = true;
            try
            {
                // Clearing AvailableAiModels clears the ComboBox visual selection,
                // so force a change notification even when targetIndex equals 0.
                SelectedAiModelIndex = -1;
                SelectedAiModelIndex = targetIndex;
            }
            finally
            {
                _suppressSettingsSave = previousSuppress;
            }
        }

        foreach (var catalogItem in ModelCatalog)
        {
            catalogItem.IsInstalled = models.Any(m =>
                m.Available
                && string.Equals(m.Id, catalogItem.ModelId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(m.Dtype, catalogItem.Dtype, StringComparison.OrdinalIgnoreCase));
        }

        foreach (var model in models)
        {
            bool exists = ModelCatalog.Any(c =>
                string.Equals(c.ModelId, model.Id, StringComparison.OrdinalIgnoreCase)
                && string.Equals(c.Dtype, model.Dtype, StringComparison.OrdinalIgnoreCase));
            if (exists)
                continue;

            var added = new ModelVariantItem(
                model.Id,
                model.Dtype,
                model.Name,
                model.Dtype.ToUpperInvariant(),
                string.Empty)
            {
                IsInstalled = model.Available,
            };
            added.ApplyLocalization(Loc);
            ModelCatalog.Add(added);
        }

        OnPropertyChanged(nameof(IsLanguagePairUnsupported));
        OnPropertyChanged(nameof(UnsupportedLanguagePairWarning));
    }
}
