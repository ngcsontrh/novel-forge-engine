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
                return "Chưa chọn truyện";

            string ext = Path.GetExtension(ActiveBook.SourceFile).TrimStart('.').ToUpperInvariant();
            string formatLabel = string.IsNullOrWhiteSpace(ext) ? "EPUB" : ext;
            return $"{ActiveBook.Title} ({formatLabel})";
        }
    }

    /// <summary>Gets the active book title for export summary.</summary>
    public string ActiveBookTitle => string.IsNullOrWhiteSpace(ActiveBook?.Title) ? "Chưa đặt tên" : ActiveBook.Title;

    /// <summary>Gets the source EPUB caption inside the metadata pane.</summary>
    public string MetaSourceText => $"Nguồn nhập: {ActiveBook?.SourceFile ?? string.Empty}";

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
    [NotifyPropertyChangedFor(nameof(AllChaptersSelectionState))]
    [NotifyPropertyChangedFor(nameof(HasSelectedChapters))]
    [NotifyPropertyChangedFor(nameof(DeleteSelectedChaptersButtonText))]
    public partial int SelectedChaptersCount { get; set; }

    /// <summary>Gets a value indicating whether at least one chapter is currently checked.</summary>
    public bool HasSelectedChapters => SelectedChaptersCount > 0;

    /// <summary>Gets the batch delete button label showing the selected chapter count.</summary>
    public string DeleteSelectedChaptersButtonText =>
        SelectedChaptersCount > 0 ? $"Xóa đã chọn ({SelectedChaptersCount})" : "Xóa đã chọn";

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
    public string TocPivotLabel => $"Mục lục ({TotalChaptersCount})";

    /// <summary>Gets the batch translate button label on the workspace strip.</summary>
    public string BatchTranslateButtonText => $"Dịch hàng loạt ({SelectedChaptersCount})";

    /// <summary>Gets the run batch untranslated button label.</summary>
    public string RunBatchUntranslatedText => $"Dịch hàng loạt ({UntranslatedChaptersCount} chương chưa dịch)";

    /// <summary>Gets a value indicating whether untranslated chapters exist for batch run.</summary>
    public bool CanRunBatchUntranslated => UntranslatedChaptersCount > 0 && !IsBatchRunning;

    /// <summary>Gets the run batch selected button label.</summary>
    public string RunBatchSelectedText => $"Dịch tất cả đã chọn ({SelectedChaptersCount})";

    /// <summary>Gets or sets the volume count subtitle under the loaded chapters stat tile.</summary>
    [ObservableProperty]
    public partial string VolumesCountText { get; set; } = "Chia thành 2 tập (quyển)";

    /// <summary>Gets or sets the selected hint under the edition state tile.</summary>
    [ObservableProperty]
    public partial string SelectedHintText { get; set; } = "8/8 chương đã chọn để xuất";

    /// <summary>Gets or sets the TOC footer summary text.</summary>
    [ObservableProperty]
    public partial string ChaptersSummaryText { get; set; } = "Đã chọn 8/8 chương";

    /// <summary>Gets or sets the workspace book strip metadata line.</summary>
    [ObservableProperty]
    public partial string WorkspaceStripMeta { get; set; } = string.Empty;

    /// <summary>Gets or sets the bottom status bar chapters summary.</summary>
    [ObservableProperty]
    public partial string StatusBarChaptersText { get; set; } = "8/8 chương";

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
            ShowToast("Không thể đọc đường dẫn tệp ebook.");
            return;
        }

        IsBusy = true;
        StatusText = "Đang trích xuất văn bản ebook...";
        try
        {
            var book = await _ebookImportService.ImportBookAsync(filePath, cancellationToken);
            if (_bookRepository is not null)
            {
                StatusText = $"Đang lưu {book.Chapters.Count} chương vào SQLite...";
                await _bookRepository.SaveAsync(book, cancellationToken);
            }

            Books.Insert(0, book);
            SwitchToBook(book, notifyToast: false);
            RebuildLibraryFilter();
            SelectedPage = NavPage.Workspace;
            SetDirty(false, $"Đã nhập và lưu {book.Chapters.Count} chương từ {book.SourceFile}.");
            ShowToast($"Đã nhập thành công: {book.Title} ({book.Chapters.Count} chương)");
        }
        catch (OperationCanceledException)
        {
            StatusText = "Đã hủy nhập ebook.";
        }
        catch (Exception ex) when (ex is EbookImportException or IOException or UnauthorizedAccessException)
        {
            StatusText = $"Lỗi nhập ebook: {ex.Message}";
            ShowToast($"Không thể nhập ebook: {ex.Message}");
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
            "Xóa sách",
            $"Xóa \"{book.Title}\" và toàn bộ chương khỏi cơ sở dữ liệu SQLite?",
            "Xóa",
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
            StatusText = $"Đã xóa sách \"{book.Title}\".";
            ShowToast($"Đã xóa sách: {book.Title}");
        }
        catch (Exception ex)
        {
            StatusText = $"Lỗi xóa sách: {ex.Message}";
            ShowToast($"Không thể xóa sách: {ex.Message}");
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
            ShowToast($"Đã chuyển sang truyện: {book.Title}");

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
            VolumesCountText = "Chưa có tập nào";
            SelectedHintText = "0/0 chương đã chọn để xuất";
            ChaptersSummaryText = "Đã chọn 0/0 chương";
            WorkspaceStripMeta = "Chưa có sách — nhập tệp ebook để bắt đầu";
            StatusBarChaptersText = "0/0 chương";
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
        VolumesCountText = $"Chia thành {ActiveBook.Volumes.Count} tập (quyển)";
        SelectedHintText = $"{selected}/{total} chương đã chọn để xuất";
        ChaptersSummaryText = $"Đã chọn {selected}/{total} chương";
        string author = string.IsNullOrWhiteSpace(ActiveBook.Author) ? "Không rõ" : ActiveBook.Author;
        WorkspaceStripMeta = $"{author} · {selected}/{total} chương đã chọn · Nguồn: {ActiveBook.SourceFile}";
        StatusBarChaptersText = $"{selected}/{total} chương";
        UpdateExportSummary();
    }
}
