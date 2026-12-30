using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Dictionary;
using NovelForgeEngine.Desktop.Services.Import;

namespace NovelForgeEngine.Desktop.ViewModels;

internal sealed partial class MainViewModel
{
    private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly StringComparer ViComparer = StringComparer.Create(ViCulture, ignoreCase: true);

    // ===== LIBRARY & BOOKS =====

    /// <summary>Gets all books in the library.</summary>
    public ObservableCollection<BookProject> Books { get; } = [];

    /// <summary>Gets the books filtered and sorted for the Import &amp; Library grid.</summary>
    public ObservableCollection<BookProject> FilteredBooks { get; } = [];

    /// <summary>Gets or sets the currently active book project.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TitleBarBookText))]
    [NotifyPropertyChangedFor(nameof(ActiveBookTitle))]
    [NotifyPropertyChangedFor(nameof(MetaSourceText))]
    public partial BookProject? ActiveBook { get; set; }

    /// <summary>Gets the active book label displayed in the top title bar.</summary>
    public string TitleBarBookText
    {
        get
        {
            if (ActiveBook is null)
                return Loc.NoBookSelected;

            string ext = Path.GetExtension(ActiveBook.SourceFile).TrimStart('.').ToUpperInvariant();
            string formatLabel = string.IsNullOrWhiteSpace(ext) ? "EPUB" : ext;
            return $"{ActiveBook.Title} ({formatLabel})";
        }
    }

    /// <summary>Gets the active book title for export summary.</summary>
    public string ActiveBookTitle => string.IsNullOrWhiteSpace(ActiveBook?.Title) ? Loc.NoBookSelected : ActiveBook.Title;

    /// <summary>Gets the source EPUB caption inside the metadata pane.</summary>
    public string MetaSourceText => Loc.FormatMetaSource(ActiveBook?.SourceFile ?? string.Empty);

    /// <summary>Gets or sets the search query for the library grid.</summary>
    [ObservableProperty]
    public partial string LibrarySearchQuery { get; set; } = string.Empty;

    /// <summary>Gets or sets the sort index for the library grid.</summary>
    [ObservableProperty]
    public partial int SelectedLibrarySortIndex { get; set; }

    /// <summary>Gets or sets the count badge text for the library grid header.</summary>
    [ObservableProperty]
    public partial string LibraryCountText { get; set; } = "0";

    // ===== STATS =====

    /// <summary>Gets or sets the total chapter count of the active book.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalChaptersText))]
    [NotifyPropertyChangedFor(nameof(TocPivotLabel))]
    [NotifyPropertyChangedFor(nameof(AllChaptersSelectionState))]
    public partial int TotalChaptersCount { get; set; }

    /// <summary>Gets or sets the selected chapter count of the active book.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatchTranslateButtonText))]
    [NotifyPropertyChangedFor(nameof(RunBatchSelectedText))]
    [NotifyPropertyChangedFor(nameof(CanRunBatchSelected))]
    [NotifyPropertyChangedFor(nameof(AllChaptersSelectionState))]
    [NotifyPropertyChangedFor(nameof(HasSelectedChapters))]
    [NotifyPropertyChangedFor(nameof(DeleteSelectedChaptersButtonText))]
    public partial int SelectedChaptersCount { get; set; }

    /// <summary>Gets a value indicating whether at least one chapter is currently checked.</summary>
    public bool HasSelectedChapters => SelectedChaptersCount > 0;

    /// <summary>Gets the batch delete button label showing the selected chapter count.</summary>
    public string DeleteSelectedChaptersButtonText => Loc.FormatDeleteSelected(SelectedChaptersCount);

    /// <summary>
    /// Gets the tri-state checkbox value representing chapter selection across the active book
    /// (<see langword="true"/> = all, <see langword="false"/> = none, <see langword="null"/> = partial).
    /// </summary>
    public bool? AllChaptersSelectionState =>
        TotalChaptersCount == 0 || SelectedChaptersCount == 0
            ? false
            : SelectedChaptersCount == TotalChaptersCount
                ? true
                : null;

    /// <summary>Gets or sets the translated chapter count of the active book.</summary>
    [ObservableProperty]
    public partial int TranslatedChaptersCount { get; set; }

    /// <summary>Gets or sets the untranslated chapter count of the active book.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UntranslatedChaptersText))]
    [NotifyPropertyChangedFor(nameof(RunBatchUntranslatedText))]
    [NotifyPropertyChangedFor(nameof(CanRunBatchUntranslated))]
    public partial int UntranslatedChaptersCount { get; set; }

    /// <summary>Gets or sets the translation completion percentage (0–100).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TranslatedPercentText))]
    public partial int TranslatedPercent { get; set; }

    /// <summary>Gets the formatted total chapters count for badges.</summary>
    public string TotalChaptersText => TotalChaptersCount.ToString(CultureInfo.InvariantCulture);

    /// <summary>Gets the formatted untranslated count for nav badge.</summary>
    public string UntranslatedChaptersText => UntranslatedChaptersCount.ToString(CultureInfo.InvariantCulture);

    /// <summary>Gets the formatted translation completion percentage.</summary>
    public string TranslatedPercentText => $"{TranslatedPercent}%";

    /// <summary>Gets the TOC pivot tab header.</summary>
    public string TocPivotLabel => Loc.FormatTocPivot(TotalChaptersCount);

    /// <summary>Gets the batch translate button label on the workspace strip.</summary>
    public string BatchTranslateButtonText => Loc.FormatBatchTranslate(SelectedChaptersCount);

    /// <summary>Gets the run batch untranslated button label.</summary>
    public string RunBatchUntranslatedText => Loc.FormatBatchUntranslated(UntranslatedChaptersCount);

    /// <summary>Gets a value indicating whether untranslated chapters exist for batch run.</summary>
    public bool CanRunBatchUntranslated => UntranslatedChaptersCount > 0 && !IsBatchRunning;

    /// <summary>Gets the run batch selected button label.</summary>
    public string RunBatchSelectedText => Loc.FormatBatchSelected(SelectedChaptersCount);

    /// <summary>Gets or sets the volume count subtitle under the loaded chapters stat tile.</summary>
    [ObservableProperty]
    public partial string VolumesCountText { get; set; } = string.Empty;

    /// <summary>Gets or sets the selected hint under the edition state tile.</summary>
    [ObservableProperty]
    public partial string SelectedHintText { get; set; } = string.Empty;

    /// <summary>Gets or sets the TOC footer summary text.</summary>
    [ObservableProperty]
    public partial string ChaptersSummaryText { get; set; } = string.Empty;

    /// <summary>Gets or sets the workspace book strip metadata line.</summary>
    [ObservableProperty]
    public partial string WorkspaceStripMeta { get; set; } = string.Empty;

    /// <summary>Gets or sets the bottom status bar chapters summary.</summary>
    [ObservableProperty]
    public partial string StatusBarChaptersText { get; set; } = string.Empty;

    // ===== HOOKS =====

    partial void OnActiveBookChanged(BookProject? value)
    {
        if (_suppressBookSync)
            return;

        if (value is null)
        {
            ClearActiveBook();
            return;
        }

        SwitchToBook(value, notifyToast: true);
    }

    partial void OnLibrarySearchQueryChanged(string value) => RebuildLibraryFilter();

    partial void OnSelectedLibrarySortIndexChanged(int value) => RebuildLibraryFilter();

    // ===== COMMANDS =====

    [RelayCommand]
    private void SelectBook(BookProject? book)
    {
        if (book is null)
            return;

        SwitchToBook(book, notifyToast: true);
        SelectedPage = NavPage.Workspace;
    }

    [RelayCommand]
    private async Task ImportEbookAsync(string? filePath, CancellationToken cancellationToken)
    {
        if (IsBusy)
            return;

        if (string.IsNullOrWhiteSpace(filePath))
        {
            ShowToast(Loc.ImportInvalidPathToast);
            return;
        }

        IsBusy = true;
        StatusText = Loc.ImportExtractingStatus;
        try
        {
            var book = await _ebookImportService.ImportBookAsync(filePath, cancellationToken);
            if (_bookRepository is not null)
            {
                StatusText = Loc.FormatImportSavingStatus(book.Chapters.Count);
                await _bookRepository.SaveAsync(book, cancellationToken);
            }

            Books.Insert(0, book);
            SwitchToBook(book, notifyToast: false);
            RebuildLibraryFilter();
            SelectedPage = NavPage.Workspace;
            SetDirty(false, Loc.FormatImportSuccessStatus(book.Chapters.Count, book.SourceFile));
            ShowToast(Loc.FormatImportSuccessToast(book.Title, book.Chapters.Count));
        }
        catch (OperationCanceledException)
        {
            StatusText = Loc.ImportCancelledStatus;
        }
        catch (Exception ex) when (ex is EbookImportException or IOException or UnauthorizedAccessException)
        {
            StatusText = Loc.FormatImportErrorStatus(ex.Message);
            ShowToast(Loc.FormatImportErrorToast(ex.Message));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void RequestDeleteBook(BookProject? book)
    {
        if (book is null)
            return;

        OpenConfirmDialog(
            Loc.DialogDeleteBookTitle,
            Loc.FormatDialogDeleteBookMessage(book.Title),
            Loc.Delete,
            () => _ = DeleteBookAsync(book),
            isDanger: true);
    }

    private async Task DeleteBookAsync(BookProject book)
    {
        try
        {
            if (_bookRepository is not null)
                await _bookRepository.DeleteAsync(book.Id);
            if (_dictionaryFileExporter is not null)
                await _dictionaryFileExporter.DeleteBookDictionaryAsync(book.Id, book.Title);

            bool wasActive = ReferenceEquals(ActiveBook, book);
            _suppressBookSync = true;
            try
            {
                Books.Remove(book);
            }
            finally
            {
                _suppressBookSync = false;
            }

            if (wasActive || ActiveBook is null)
            {
                if (Books.Count > 0)
                    SwitchToBook(Books[0], notifyToast: false);
                else
                    ClearActiveBook();
            }

            RebuildLibraryFilter();
            StatusText = Loc.FormatBookDeletedStatus(book.Title);
            ShowToast(Loc.FormatBookDeletedToast(book.Title));
        }
        catch (Exception ex)
        {
            StatusText = Loc.FormatBookDeleteErrorStatus(ex.Message);
            ShowToast(Loc.FormatBookDeleteErrorToast(ex.Message));
        }
    }

    // ===== HELPERS =====

    private void SwitchToBook(BookProject book, bool notifyToast)
    {
        CancelPendingDictionaryAutoSaves();
        _suppressBookSync = true;
        try
        {
            foreach (var b in Books)
                b.IsActive = ReferenceEquals(b, book);

            ActiveBook = book;
            ActiveChapters = book.Chapters;

            SyncMetadataFromBook(book);
            SetDictionaryRawTextSilently(DictionaryTextCodec.FormatRaw(book.DictionaryEntries));
            AttachDictionaryEntryListeners();
            RebuildDictionaryFilter();
            RebuildChapterTree();

            var activeCh = book.Chapters.FirstOrDefault(c => c.Id == book.ActiveChapterId)
                ?? book.Chapters.FirstOrDefault();
            if (activeCh is not null)
                LoadEditorChapter(activeCh);
            else
                ActiveChapter = null;

            UpdateStats();
            OnPropertyChanged(nameof(TitleBarBookText));
            OnPropertyChanged(nameof(ActiveBookTitle));
            OnPropertyChanged(nameof(MetaSourceText));
        }
        finally
        {
            _suppressBookSync = false;
        }

        if (notifyToast)
            ShowToast(Loc.FormatBookSwitchedToast(book.Title));

        ScheduleSettingsAutoSave();
    }

    private void RebuildLibraryFilter()
    {
        string q = LibrarySearchQuery.Trim();
        IEnumerable<BookProject> query = Books;
        if (q.Length > 0)
        {
            query = query.Where(b =>
                b.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
                || b.Author.Contains(q, StringComparison.OrdinalIgnoreCase)
                || b.SourceFile.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        query = SelectedLibrarySortIndex switch
        {
            1 => query.OrderBy(b => b.Title, ViComparer),
            2 => query.OrderByDescending(b => b.Title, ViComparer),
            3 => query.OrderByDescending(b => b.ChapterCount),
            4 => query.OrderBy(b => b.ChapterCount),
            5 => query.OrderBy(b => b.Author, ViComparer),
            _ => query.OrderByDescending(b => b.UpdatedTimestamp),
        };

        FilteredBooks.Clear();
        foreach (var b in query)
            FilteredBooks.Add(b);

        LibraryCountText = FilteredBooks.Count.ToString(CultureInfo.InvariantCulture);
    }

    private void ClearActiveBook()
    {
        CancelPendingDictionaryAutoSaves();
        DetachDictionaryEntryListeners();
        _suppressBookSync = true;
        try
        {
            ActiveBook = null;
            ActiveChapters = [];
            VisibleTocItems = [];
            ClearEditorPane();
            SyncMetadataFromEmpty();
            SetDictionaryRawTextSilently(string.Empty);
            RebuildDictionaryFilter();
            UpdateStats();
            OnPropertyChanged(nameof(TitleBarBookText));
            OnPropertyChanged(nameof(ActiveBookTitle));
            OnPropertyChanged(nameof(MetaSourceText));
        }
        finally
        {
            _suppressBookSync = false;
        }

        ScheduleSettingsAutoSave();
    }

    private void UpdateStats()
    {
        if (ActiveBook is null)
        {
            TotalChaptersCount = 0;
            SelectedChaptersCount = 0;
            TranslatedChaptersCount = 0;
            UntranslatedChaptersCount = 0;
            TranslatedPercent = 0;
            VolumesCountText = Loc.FormatVolumesCount(0);
            SelectedHintText = Loc.FormatSelectedHint(0, 0);
            ChaptersSummaryText = Loc.FormatChaptersSummary(0, 0);
            WorkspaceStripMeta = Loc.WorkspaceStripEmpty;
            StatusBarChaptersText = Loc.FormatStatusBarChapters(0, 0);
            UpdateExportSummary();
            return;
        }

        int total = ActiveBook.Chapters.Count;
        int selected = ActiveBook.Chapters.Count(c => c.IsSelected);
        int translated = ActiveBook.Chapters.Count(c => c.Status != ChapterStatus.Untranslated);
        int untranslated = total - translated;
        int pct = total > 0 ? (int)Math.Round((double)translated / total * 100, MidpointRounding.AwayFromZero) : 0;

        TotalChaptersCount = total;
        SelectedChaptersCount = selected;
        TranslatedChaptersCount = translated;
        UntranslatedChaptersCount = untranslated;
        TranslatedPercent = pct;
        VolumesCountText = Loc.FormatVolumesCount(ActiveBook.Volumes.Count);
        SelectedHintText = Loc.FormatSelectedHint(selected, total);
        ChaptersSummaryText = Loc.FormatChaptersSummary(selected, total);
        WorkspaceStripMeta = Loc.FormatWorkspaceStripMeta(ActiveBook.Author, selected, total, ActiveBook.SourceFile);
        StatusBarChaptersText = Loc.FormatStatusBarChapters(selected, total);
        UpdateExportSummary();
    }
}
