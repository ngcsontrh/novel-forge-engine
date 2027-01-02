using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovelForgeEngine.Desktop.Data;
using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Export;
using NovelForgeEngine.Desktop.Services.Sidecar;
using NovelForgeEngine.Desktop.Services.Text;

namespace NovelForgeEngine.Desktop.ViewModels;

internal sealed partial class MainViewModel
{
    private CancellationTokenSource? _metaAutoSaveCts;

    // ===== WORKSPACE SIDEBAR & PIVOT =====

    /// <summary>Gets or sets a value indicating whether the workspace left panel is visible.</summary>
    [ObservableProperty]
    public partial bool IsWorkspaceSidebarVisible { get; set; } = true;

    /// <summary>Gets or sets the active side pivot tab index (<c>0</c> = Mục lục, <c>1</c> = Thông tin &amp; Bìa, <c>2</c> = Từ điển dịch).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTocTabActive))]
    [NotifyPropertyChangedFor(nameof(IsMetaTabActive))]
    [NotifyPropertyChangedFor(nameof(IsDictionaryTabActive))]
    public partial int ActiveWorkspaceSideTab { get; set; }

    /// <summary>Gets a value indicating whether the table-of-contents pivot tab is selected.</summary>
    public bool IsTocTabActive => ActiveWorkspaceSideTab == 0;

    /// <summary>Gets a value indicating whether the metadata &amp; cover pivot tab is selected.</summary>
    public bool IsMetaTabActive => ActiveWorkspaceSideTab == 1;

    /// <summary>Gets a value indicating whether the translation dictionary pivot tab is selected.</summary>
    public bool IsDictionaryTabActive => ActiveWorkspaceSideTab == 2;

    /// <summary>Gets or sets the search query for the chapter tree.</summary>
    [ObservableProperty]
    public partial string ChapterSearchQuery { get; set; } = string.Empty;

    /// <summary>Gets or sets the chapter search scope index (<c>0</c>=Title &amp; Content, <c>1</c>=Title, <c>2</c>=Content).</summary>
    [ObservableProperty]
    public partial int SelectedChapterSearchScopeIndex { get; set; }

    /// <summary>Gets or sets the status filter index (<c>0</c>=All, <c>1</c>=Translated, <c>2</c>=Untranslated, <c>3</c>=Edited).</summary>
    [ObservableProperty]
    public partial int SelectedChapterFilterIndex { get; set; }

    /// <summary>Gets the flattened rows rendered in the virtualized TOC <c>ListBox</c>.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<TocRowItem> VisibleTocItems { get; set; } = [];

    /// <summary>Gets all chapters in the active book for the editor dropdown selector.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ChapterItem> ActiveChapters { get; set; } = [];

    // ===== METADATA & COVER =====

    /// <summary>Gets or sets the edited book title.</summary>
    [ObservableProperty]
    public partial string MetaTitle { get; set; } = string.Empty;

    /// <summary>Gets or sets the edited book author.</summary>
    [ObservableProperty]
    public partial string MetaAuthor { get; set; } = string.Empty;

    /// <summary>Gets or sets the edited book language index (<c>0</c>=vi, <c>1</c>=zh, <c>2</c>=en).</summary>
    [ObservableProperty]
    public partial int SelectedMetaLanguageIndex { get; set; }

    /// <summary>Gets or sets the comma-separated book tags.</summary>
    [ObservableProperty]
    public partial string MetaTags { get; set; } = string.Empty;

    /// <summary>Gets the parsed tag pills displayed under the tags input.</summary>
    public ObservableCollection<string> MetaTagPills { get; } = [];

    /// <summary>Gets or sets the edited book description.</summary>
    [ObservableProperty]
    public partial string MetaDescription { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the cover preview lightbox is open.</summary>
    [ObservableProperty]
    public partial bool IsCoverPreviewOpen { get; set; }

    // ===== SPLIT-PANE EDITOR =====

    /// <summary>Gets or sets the currently open chapter in the split editor.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditorStatus))]
    [NotifyPropertyChangedFor(nameof(EditorStatusLabel))]
    [NotifyPropertyChangedFor(nameof(IsEditorStatusEdited))]
    [NotifyPropertyChangedFor(nameof(IsEditorStatusTranslated))]
    [NotifyPropertyChangedFor(nameof(IsEditorStatusUntranslated))]
    public partial ChapterItem? ActiveChapter { get; set; }

    /// <summary>Gets or sets the read-only original chapter title.</summary>
    [ObservableProperty]
    public partial string OrigTitle { get; set; } = string.Empty;

    /// <summary>Gets or sets the read-only original chapter content.</summary>
    [ObservableProperty]
    public partial string OrigContent { get; set; } = string.Empty;

    /// <summary>Gets or sets the editable working-copy title.</summary>
    [ObservableProperty]
    public partial string TransTitle { get; set; } = string.Empty;

    /// <summary>Gets or sets the editable working-copy content.</summary>
    [ObservableProperty]
    public partial string TransContent { get; set; } = string.Empty;

    /// <summary>Gets or sets the original character count footer label.</summary>
    [ObservableProperty]
    public partial string OrigCharCountText { get; set; } = string.Empty;

    /// <summary>Gets or sets the editable word count footer label.</summary>
    [ObservableProperty]
    public partial string TransWordCountText { get; set; } = string.Empty;

    /// <summary>Gets or sets the editor dirty sync indicator text.</summary>
    [ObservableProperty]
    public partial string EditorDirtyText { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether a single-chapter AI translation simulation is running.</summary>
    [ObservableProperty]
    public partial bool IsTranslatingSingle { get; set; }

    // ===== EDITOR FIND & REPLACE (CURRENT CHAPTER) =====

    private readonly record struct EditorFindMatch(ChapterItem Chapter, int Start, int Length, bool IsTitle = false);

    private readonly List<EditorFindMatch> _editorFindMatches = [];
    private readonly List<EditorFindMatch> _bookFindMatches = [];
    private readonly HashSet<ChapterItem> _bookFindMatchedChapters = [];
    private int _bookFindMatchedChapterCount;
    private bool _suppressFindMatchReset;

    /// <summary>Raised when the editor should highlight a text span (<c>start</c>, <c>length</c>, <c>isTitle</c>).</summary>
    public event Action<int, int, bool>? EditorSelectionRequested;

    /// <summary>Raised when the set of highlighted search matches in the active chapter body changes.</summary>
    public event Action<IReadOnlyList<(int Start, int Length, bool IsActive)>>? EditorHighlightsChanged;

    /// <summary>Raised when the set of highlighted search matches in the active chapter title changes.</summary>
    public event Action<IReadOnlyList<(int Start, int Length, bool IsActive)>>? EditorTitleHighlightsChanged;

    /// <summary>Gets or sets a value indicating whether the editor find &amp; replace bar is visible.</summary>
    [ObservableProperty]
    public partial bool IsFindReplaceOpen { get; set; }

    /// <summary>Gets or sets the search query for finding text inside the editable chapter content.</summary>
    [ObservableProperty]
    public partial string EditorFindQuery { get; set; } = string.Empty;

    /// <summary>Gets or sets the replacement text for the editable chapter content.</summary>
    [ObservableProperty]
    public partial string EditorReplaceText { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether editor find &amp; replace is case-sensitive.</summary>
    [ObservableProperty]
    public partial bool EditorFindMatchCase { get; set; }

    /// <summary>Gets or sets the total match count for the current find query.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEditorFindMatches))]
    public partial int EditorFindMatchCount { get; set; }

    /// <summary>Gets or sets the 0-based index of the active match (<c>-1</c> when none).</summary>
    [ObservableProperty]
    public partial int EditorFindMatchIndex { get; set; } = -1;

    /// <summary>Gets or sets the formatted match counter text (e.g. <c>1/5</c>).</summary>
    [ObservableProperty]
    public partial string EditorFindStatusText { get; set; } = string.Empty;

    /// <summary>Gets a value indicating whether at least one match exists in the editable content.</summary>
    public bool HasEditorFindMatches => EditorFindMatchCount > 0;

    // ===== BOOK-WIDE FIND & REPLACE (ALL CHAPTERS) =====

    /// <summary>Gets or sets a value indicating whether the book-wide find &amp; replace bar in the top strip is visible.</summary>
    [ObservableProperty]
    public partial bool IsBookFindReplaceOpen { get; set; }

    /// <summary>Gets or sets the search query for finding text across all chapters.</summary>
    [ObservableProperty]
    public partial string BookFindQuery { get; set; } = string.Empty;

    /// <summary>Gets or sets the replacement text for replacing across all chapters.</summary>
    [ObservableProperty]
    public partial string BookReplaceText { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether book-wide find &amp; replace is case-sensitive.</summary>
    [ObservableProperty]
    public partial bool BookFindMatchCase { get; set; }

    /// <summary>Gets or sets the total match count across all chapters.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBookFindMatches))]
    public partial int BookFindMatchCount { get; set; }

    /// <summary>Gets or sets the 0-based index of the active book-wide match (<c>-1</c> when none).</summary>
    [ObservableProperty]
    public partial int BookFindMatchIndex { get; set; } = -1;

    /// <summary>Gets or sets the formatted match counter text for book-wide search (e.g. <c>1/12 · 3 ch.</c>).</summary>
    [ObservableProperty]
    public partial string BookFindStatusText { get; set; } = string.Empty;

    /// <summary>Gets a value indicating whether at least one match exists across all chapters.</summary>
    public bool HasBookFindMatches => BookFindMatchCount > 0;

    /// <summary>Gets the current chapter status.</summary>
    public ChapterStatus EditorStatus => ActiveChapter?.Status ?? ChapterStatus.Untranslated;

    /// <summary>Gets the current chapter status badge label.</summary>
    public string EditorStatusLabel => EditorStatus switch
    {
        ChapterStatus.Edited => Loc.ChapterStatusEdited,
        ChapterStatus.Translated => Loc.ChapterStatusTranslated,
        _ => Loc.ChapterStatusUntranslated,
    };

    /// <summary>Gets a value indicating whether the active chapter status is Edited.</summary>
    public bool IsEditorStatusEdited => EditorStatus == ChapterStatus.Edited;

    /// <summary>Gets a value indicating whether the active chapter status is Translated.</summary>
    public bool IsEditorStatusTranslated => EditorStatus == ChapterStatus.Translated;

    /// <summary>Gets a value indicating whether the active chapter status is Untranslated.</summary>
    public bool IsEditorStatusUntranslated => EditorStatus == ChapterStatus.Untranslated;

    // ===== HOOKS =====

    partial void OnChapterSearchQueryChanged(string value) => RebuildChapterTree();

    partial void OnSelectedChapterSearchScopeIndexChanged(int value) => RebuildChapterTree();

    partial void OnSelectedChapterFilterIndexChanged(int value) => RebuildChapterTree();

    partial void OnMetaTitleChanged(string value)
    {
        if (_suppressMetaDirty || ActiveBook is null)
            return;

        ActiveBook.Title = value;
        OnPropertyChanged(nameof(TitleBarBookText));
        OnPropertyChanged(nameof(ActiveBookTitle));
        UpdateStats();
        SetDirty(true);
        ScheduleMetadataAutoSave();
    }

    partial void OnMetaAuthorChanged(string value)
    {
        if (_suppressMetaDirty || ActiveBook is null)
            return;

        ActiveBook.Author = value;
        UpdateStats();
        SetDirty(true);
        ScheduleMetadataAutoSave();
    }

    partial void OnSelectedMetaLanguageIndexChanged(int value)
    {
        if (_suppressMetaDirty || ActiveBook is null)
            return;

        ActiveBook.Language = value switch
        {
            1 => "zh",
            2 => "en",
            _ => "vi",
        };
        SetDirty(true);
        ScheduleMetadataAutoSave();
    }

    partial void OnMetaTagsChanged(string value)
    {
        RebuildTagPills(value);
        if (_suppressMetaDirty || ActiveBook is null)
            return;

        ActiveBook.Tags = value;
        SetDirty(true);
        ScheduleMetadataAutoSave();
    }

    partial void OnMetaDescriptionChanged(string value)
    {
        if (_suppressMetaDirty || ActiveBook is null)
            return;

        ActiveBook.Description = value;
        SetDirty(true);
        ScheduleMetadataAutoSave();
    }

    partial void OnActiveChapterChanged(ChapterItem? value)
    {
        if (_suppressBookSync || value is null)
            return;

        LoadEditorChapter(value);
    }

    partial void OnTransTitleChanged(string value)
    {
        if (!_suppressEditorDirty)
            EditorDirtyText = Loc.EditorUnsavedChapter;
        if (!_suppressFindMatchReset)
        {
            if (IsFindReplaceOpen)
                RefreshEditorFindMatches(selectNearestFromIndex: -1, requestSelection: false);
            if (IsBookFindReplaceOpen)
                RefreshBookFindMatches(selectNearestFromIndex: -1, requestSelection: false);
        }
    }

    partial void OnTransContentChanged(string value)
    {
        UpdateEditorCounts();
        if (!_suppressEditorDirty)
            EditorDirtyText = Loc.EditorUnsavedChapter;
        if (!_suppressFindMatchReset)
        {
            if (IsFindReplaceOpen)
                RefreshEditorFindMatches(selectNearestFromIndex: -1, requestSelection: false);
            if (IsBookFindReplaceOpen)
                RefreshBookFindMatches(selectNearestFromIndex: -1, requestSelection: false);
        }
    }

    partial void OnEditorFindQueryChanged(string value)
    {
        if (IsFindReplaceOpen)
            RefreshEditorFindMatches(selectNearestFromIndex: 0, requestSelection: value.Length > 0);
    }

    partial void OnEditorFindMatchCaseChanged(bool value)
    {
        if (IsFindReplaceOpen)
            RefreshEditorFindMatches(selectNearestFromIndex: 0, requestSelection: EditorFindQuery.Length > 0);
    }

    partial void OnIsFindReplaceOpenChanged(bool value)
    {
        if (value)
            RefreshEditorFindMatches(selectNearestFromIndex: 0, requestSelection: false);
        else
            PublishEditorHighlights();
    }

    partial void OnBookFindQueryChanged(string value)
    {
        if (IsBookFindReplaceOpen)
        {
            RefreshBookFindMatches(selectNearestFromIndex: 0, requestSelection: value.Length > 0);
            RebuildChapterTree();
        }
    }

    partial void OnBookFindMatchCaseChanged(bool value)
    {
        if (IsBookFindReplaceOpen)
        {
            RefreshBookFindMatches(selectNearestFromIndex: 0, requestSelection: BookFindQuery.Length > 0);
            RebuildChapterTree();
        }
    }

    partial void OnIsBookFindReplaceOpenChanged(bool value)
    {
        if (value)
            RefreshBookFindMatches(selectNearestFromIndex: 0, requestSelection: false);
        else
            PublishEditorHighlights();

        RebuildChapterTree();
    }

    // ===== SIDEBAR, TOC & CHAPTER COMMANDS =====

    [RelayCommand]
    private void ToggleWorkspaceSidebar() => IsWorkspaceSidebarVisible = !IsWorkspaceSidebarVisible;

    [RelayCommand]
    private void SelectSideTab(string tabIndex)
    {
        if (int.TryParse(tabIndex, NumberStyles.Integer, CultureInfo.InvariantCulture, out int index))
            ActiveWorkspaceSideTab = index;
    }

    [RelayCommand]
    private void ToggleVolume(VolumeItem? volume)
    {
        if (volume is null)
            return;

        volume.IsExpanded = !volume.IsExpanded;
        RebuildChapterTree();
    }

    [RelayCommand]
    private void SelectChapter(ChapterItem? chapter)
    {
        if (chapter is not null)
            LoadEditorChapter(chapter);
    }

    [RelayCommand]
    private void ChapterSelectionChanged() => UpdateStats();

    [RelayCommand]
    private void ToggleSelectAllChapters()
    {
        if (ActiveBook is null)
            return;

        bool selectAll = SelectedChaptersCount < TotalChaptersCount;
        foreach (var ch in ActiveBook.Chapters)
            ch.IsSelected = selectAll;

        UpdateStats();
    }

    [RelayCommand]
    private void SelectAllChapters()
    {
        if (ActiveBook is null)
            return;

        foreach (var ch in ActiveBook.Chapters)
            ch.IsSelected = true;

        UpdateStats();
    }

    [RelayCommand]
    private void DeselectAllChapters()
    {
        if (ActiveBook is null)
            return;

        foreach (var ch in ActiveBook.Chapters)
            ch.IsSelected = false;

        UpdateStats();
    }

    [RelayCommand]
    private void RequestDeleteChapter(ChapterItem? chapter)
    {
        if (chapter is null || ActiveBook is null)
            return;

        OpenConfirmDialog(
            Loc.DialogDeleteChapterTitle,
            Loc.FormatDialogDeleteChapterMessage(chapter.DisplayTitle),
            Loc.Delete,
            () => _ = DeleteChapterCoreAsync(chapter),
            isDanger: true);
    }

    private async Task DeleteChapterCoreAsync(ChapterItem chapter)
    {
        if (ActiveBook is null)
            return;

        var book = ActiveBook;
        book.Chapters.Remove(chapter);
        book.ChapterCount = book.Chapters.Count;
        ActiveChapters = book.Chapters;
        string nextActiveId = book.ActiveChapterId;
        if (ActiveChapter?.Id == chapter.Id)
        {
            var next = book.Chapters.FirstOrDefault();
            if (next is not null)
            {
                LoadEditorChapter(next);
                nextActiveId = next.Id;
            }
            else
            {
                ClearEditorPane();
                nextActiveId = string.Empty;
            }
        }

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        book.UpdatedTimestamp = now;
        book.UpdatedDisplay = SqliteNovelDbContextFactory.FormatTimestamp(now);
        book.ActiveChapterId = nextActiveId;

        if (_chapterRepository is not null)
            await _chapterRepository.DeleteAsync(book.Id, chapter.Id, nextActiveId, now);

        SetDirty(false, Loc.FormatChapterDeletedStatus(chapter.DisplayTitle));
        RebuildChapterTree();
        UpdateStats();
        ShowToast(Loc.ChapterDeletedToast);
    }

    [RelayCommand]
    private void RequestDeleteSelectedChapters()
    {
        if (ActiveBook is null)
            return;

        var selected = ActiveBook.Chapters.Where(c => c.IsSelected).ToList();
        if (selected.Count == 0)
            return;

        OpenConfirmDialog(
            Loc.DialogDeleteSelectedTitle,
            Loc.FormatDialogDeleteSelectedMessage(selected.Count),
            Loc.Delete,
            () => _ = DeleteSelectedChaptersCoreAsync(selected),
            isDanger: true);
    }

    private async Task DeleteSelectedChaptersCoreAsync(List<ChapterItem> selected)
    {
        if (ActiveBook is null)
            return;

        var book = ActiveBook;
        var idsToDelete = new HashSet<string>(selected.Select(c => c.Id), StringComparer.Ordinal);
        bool activeDeleted = ActiveChapter is not null && idsToDelete.Contains(ActiveChapter.Id);

        for (int i = book.Chapters.Count - 1; i >= 0; i--)
        {
            if (idsToDelete.Contains(book.Chapters[i].Id))
                book.Chapters.RemoveAt(i);
        }

        book.ChapterCount = book.Chapters.Count;
        ActiveChapters = book.Chapters;

        string nextActiveId = book.ActiveChapterId;
        if (activeDeleted)
        {
            var next = book.Chapters.FirstOrDefault();
            if (next is not null)
            {
                LoadEditorChapter(next);
                nextActiveId = next.Id;
            }
            else
            {
                ClearEditorPane();
                nextActiveId = string.Empty;
            }
        }

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        book.UpdatedTimestamp = now;
        book.UpdatedDisplay = SqliteNovelDbContextFactory.FormatTimestamp(now);
        book.ActiveChapterId = nextActiveId;

        if (_chapterRepository is not null)
            await _chapterRepository.DeleteManyAsync(book.Id, [.. idsToDelete], nextActiveId, now);

        SetDirty(false, Loc.FormatSelectedDeletedStatus(idsToDelete.Count));
        RebuildChapterTree();
        UpdateStats();
        ShowToast(Loc.FormatSelectedDeletedToast(idsToDelete.Count));
    }

    // ===== METADATA & COVER COMMANDS =====

    /// <summary>
    /// Replaces the active book's cover image from a local file path and persists it to SQLite.
    /// </summary>
    /// <param name="filePath">Local image file path.</param>
    public void UpdateCoverFromFile(string filePath)
    {
        if (ActiveBook is null || string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return;

        byte[] bytes = File.ReadAllBytes(filePath);
        using var stream = new MemoryStream(bytes, writable: false);
        var bitmap = new Bitmap(stream);
        ActiveBook.CoverBytes = bytes;
        ActiveBook.CoverBitmap = bitmap;
        ActiveBook.HasCover = true;
        ActiveBook.CoverWidth = bitmap.PixelSize.Width;
        ActiveBook.CoverHeight = bitmap.PixelSize.Height;
        SetDirty(true);
        UpdateExportSummary();
        _ = PersistBookMetadataAsync();
        ShowToast(Loc.CoverUpdatedToast);
    }

    [RelayCommand]
    private void RequestRemoveCover()
    {
        if (ActiveBook is null)
            return;

        OpenConfirmDialog(
            Loc.DialogRemoveCoverTitle,
            Loc.DialogRemoveCoverMessage,
            Loc.DialogRemoveCoverOk,
            () =>
            {
                ActiveBook.CoverBytes = null;
                ActiveBook.CoverBitmap = null;
                ActiveBook.HasCover = false;
                ActiveBook.CoverWidth = 0;
                ActiveBook.CoverHeight = 0;
                SetDirty(true);
                UpdateExportSummary();
                _ = PersistBookMetadataAsync();
                ShowToast(Loc.CoverRemovedToast);
            },
            isDanger: true);
    }

    [RelayCommand]
    private void OpenCoverPreview()
    {
        if (ActiveBook is { HasCover: true, CoverBitmap: not null })
            IsCoverPreviewOpen = true;
    }

    [RelayCommand]
    private void CloseCoverPreview() => IsCoverPreviewOpen = false;

    [RelayCommand]
    private void RestoreCover()
    {
        if (ActiveBook is null)
            return;

        if (ActiveBook.OriginalCoverBytes is { Length: > 0 } originalBytes)
        {
            Bitmap? bitmap = null;
            int width = ActiveBook.OriginalCoverWidth;
            int height = ActiveBook.OriginalCoverHeight;
            try
            {
                using var stream = new MemoryStream(originalBytes, writable: false);
                bitmap = new Bitmap(stream);
                width = bitmap.PixelSize.Width;
                height = bitmap.PixelSize.Height;
            }
            catch
            {
                // Keep stored bytes even if decoding fails in headless environments.
            }

            ActiveBook.CoverBytes = originalBytes;
            ActiveBook.CoverBitmap = bitmap;
            ActiveBook.HasCover = true;
            ActiveBook.CoverWidth = width;
            ActiveBook.CoverHeight = height;
            ShowToast(Loc.CoverRestoredToast);
        }
        else
        {
            ActiveBook.CoverBytes = null;
            ActiveBook.CoverBitmap = null;
            ActiveBook.HasCover = false;
            ActiveBook.CoverWidth = 0;
            ActiveBook.CoverHeight = 0;
            ShowToast(Loc.CoverNoOriginalToast);
        }

        SetDirty(true);
        UpdateExportSummary();
        _ = PersistBookMetadataAsync();
    }

    [RelayCommand]
    private async Task FitCoverToKindleAsync()
    {
        if (ActiveBook is null || ActiveBook.CoverBytes is not { Length: > 0 } rawBytes)
        {
            ShowToast(Loc.CoverMissingForCropToast);
            return;
        }

        var book = ActiveBook;
        var result = await Task.Run(() => EpubCoverProcessor.CropToKindleAspectRatio(rawBytes));
        if (result is null)
        {
            ShowToast(Loc.CoverProcessErrorToast);
            return;
        }

        if (!result.WasModified)
        {
            ShowToast(Loc.FormatCoverAlreadyKindleToast(result.Width, result.Height));
            return;
        }

        Bitmap? bitmap = null;
        try
        {
            using var stream = new MemoryStream(result.Data, writable: false);
            bitmap = new Bitmap(stream);
        }
        catch
        {
            // Keep stored bytes even if decoding fails in headless environments.
        }

        book.CoverBytes = result.Data;
        book.CoverBitmap = bitmap;
        book.HasCover = true;
        book.CoverWidth = result.Width;
        book.CoverHeight = result.Height;
        SetDirty(true);
        UpdateExportSummary();
        await PersistBookMetadataAsync();
        ShowToast(Loc.FormatCoverCroppedKindleToast(result.Width, result.Height));
    }

    // ===== EDITOR COMMANDS =====

    [RelayCommand]
    private void PrevChapter()
    {
        if (ActiveBook is null || ActiveChapter is null)
            return;

        int index = ActiveBook.Chapters.IndexOf(ActiveChapter);
        if (index > 0)
            LoadEditorChapter(ActiveBook.Chapters[index - 1]);
    }

    [RelayCommand]
    private void NextChapter()
    {
        if (ActiveBook is null || ActiveChapter is null)
            return;

        int index = ActiveBook.Chapters.IndexOf(ActiveChapter);
        if (index >= 0 && index < ActiveBook.Chapters.Count - 1)
            LoadEditorChapter(ActiveBook.Chapters[index + 1]);
    }

    [RelayCommand]
    private void FormatSingleChapter()
    {
        TransContent = NovelTextFormatter.Normalize(TransContent);
        EditorDirtyText = Loc.EditorFormattedUnsaved;
        UpdateEditorCounts();
        ShowToast(Loc.FormatSingleToast);
    }

    [RelayCommand]
    private void ToggleFindReplace() => IsFindReplaceOpen = !IsFindReplaceOpen;

    [RelayCommand]
    private void OpenFindReplace() => IsFindReplaceOpen = true;

    [RelayCommand]
    private void CloseFindReplace() => IsFindReplaceOpen = false;

    [RelayCommand]
    private void FindNextInEditor()
    {
        if (string.IsNullOrEmpty(EditorFindQuery))
            return;

        if (_editorFindMatches.Count == 0)
            RefreshEditorFindMatches(selectNearestFromIndex: 0, requestSelection: false);

        if (_editorFindMatches.Count == 0)
            return;

        int next = (EditorFindMatchIndex + 1) % _editorFindMatches.Count;
        EditorFindMatchIndex = next;
        UpdateEditorFindStatus();
        PublishEditorHighlights();
        NavigateToCurrentEditorMatch();
    }

    [RelayCommand]
    private void FindPreviousInEditor()
    {
        if (string.IsNullOrEmpty(EditorFindQuery))
            return;

        if (_editorFindMatches.Count == 0)
            RefreshEditorFindMatches(selectNearestFromIndex: 0, requestSelection: false);

        if (_editorFindMatches.Count == 0)
            return;

        int prev = EditorFindMatchIndex <= 0 ? _editorFindMatches.Count - 1 : EditorFindMatchIndex - 1;
        EditorFindMatchIndex = prev;
        UpdateEditorFindStatus();
        PublishEditorHighlights();
        NavigateToCurrentEditorMatch();
    }

    [RelayCommand]
    private void ReplaceCurrentInEditor()
    {
        if (string.IsNullOrEmpty(EditorFindQuery))
            return;

        if (_editorFindMatches.Count == 0)
            RefreshEditorFindMatches(selectNearestFromIndex: 0, requestSelection: false);

        if (_editorFindMatches.Count == 0)
        {
            ShowToast(Loc.EditorReplaceNoMatchesToast);
            return;
        }

        int idx = Math.Clamp(EditorFindMatchIndex, 0, _editorFindMatches.Count - 1);
        var match = _editorFindMatches[idx];
        if (!ReferenceEquals(match.Chapter, ActiveChapter))
        {
            SyncActiveEditorToChapter();
            _suppressFindMatchReset = true;
            try
            {
                LoadEditorChapter(match.Chapter);
            }
            finally
            {
                _suppressFindMatchReset = false;
            }
        }

        string targetText = match.IsTitle ? TransTitle : TransContent;
        if (match.Start < 0 || match.Start + match.Length > targetText.Length)
        {
            RefreshEditorFindMatches(selectNearestFromIndex: 0, requestSelection: false);
            return;
        }

        string replacement = EditorReplaceText;
        string updated = string.Concat(
            targetText.AsSpan(0, match.Start),
            replacement,
            targetText.AsSpan(match.Start + match.Length));

        _suppressFindMatchReset = true;
        try
        {
            if (match.IsTitle)
                TransTitle = updated;
            else
                TransContent = updated;
        }
        finally
        {
            _suppressFindMatchReset = false;
        }

        EditorDirtyText = Loc.EditorUnsavedChapter;
        RefreshEditorFindMatches(
            selectNearestFromIndex: match.Start + replacement.Length,
            requestSelection: true,
            preferredChapter: match.Chapter,
            preferredIsTitle: match.IsTitle);
        ShowToast(Loc.EditorReplacedOneToast);
    }

    [RelayCommand]
    private void ReplaceAllInEditor()
    {
        string query = EditorFindQuery;
        if (string.IsNullOrEmpty(query))
            return;

        var comparison = EditorFindMatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var (updatedTitle, titleCount) = ReplaceOccurrences(TransTitle, query, EditorReplaceText, comparison);
        var (updatedContent, contentCount) = ReplaceOccurrences(TransContent, query, EditorReplaceText, comparison);
        int totalCount = titleCount + contentCount;
        if (totalCount == 0)
        {
            RefreshEditorFindMatches(selectNearestFromIndex: -1, requestSelection: false);
            ShowToast(Loc.EditorReplaceNoMatchesToast);
            return;
        }

        _suppressFindMatchReset = true;
        try
        {
            if (titleCount > 0)
                TransTitle = updatedTitle;
            if (contentCount > 0)
                TransContent = updatedContent;
        }
        finally
        {
            _suppressFindMatchReset = false;
        }

        EditorDirtyText = Loc.EditorUnsavedChapter;
        RefreshEditorFindMatches(selectNearestFromIndex: -1, requestSelection: false);
        ShowToast(Loc.FormatEditorReplacedAllToast(totalCount));
    }

    // ===== BOOK-WIDE FIND & REPLACE COMMANDS =====

    [RelayCommand]
    private void ToggleBookFindReplace() => IsBookFindReplaceOpen = !IsBookFindReplaceOpen;

    [RelayCommand]
    private void OpenBookFindReplace() => IsBookFindReplaceOpen = true;

    [RelayCommand]
    private void CloseBookFindReplace() => IsBookFindReplaceOpen = false;

    [RelayCommand]
    private void FindNextInBook()
    {
        if (string.IsNullOrEmpty(BookFindQuery))
            return;

        if (_bookFindMatches.Count == 0)
            RefreshBookFindMatches(selectNearestFromIndex: 0, requestSelection: false);

        if (_bookFindMatches.Count == 0)
            return;

        int next = (BookFindMatchIndex + 1) % _bookFindMatches.Count;
        BookFindMatchIndex = next;
        UpdateBookFindStatus();
        NavigateToMatch(_bookFindMatches[next]);
        PublishEditorHighlights();
    }

    [RelayCommand]
    private void FindPreviousInBook()
    {
        if (string.IsNullOrEmpty(BookFindQuery))
            return;

        if (_bookFindMatches.Count == 0)
            RefreshBookFindMatches(selectNearestFromIndex: 0, requestSelection: false);

        if (_bookFindMatches.Count == 0)
            return;

        int prev = BookFindMatchIndex <= 0 ? _bookFindMatches.Count - 1 : BookFindMatchIndex - 1;
        BookFindMatchIndex = prev;
        UpdateBookFindStatus();
        NavigateToMatch(_bookFindMatches[prev]);
        PublishEditorHighlights();
    }

    [RelayCommand]
    private void ReplaceCurrentInBook()
    {
        if (string.IsNullOrEmpty(BookFindQuery))
            return;

        if (_bookFindMatches.Count == 0)
            RefreshBookFindMatches(selectNearestFromIndex: 0, requestSelection: false);

        if (_bookFindMatches.Count == 0)
        {
            ShowToast(Loc.EditorReplaceNoMatchesToast);
            return;
        }

        int idx = Math.Clamp(BookFindMatchIndex, 0, _bookFindMatches.Count - 1);
        var match = _bookFindMatches[idx];
        if (!ReferenceEquals(match.Chapter, ActiveChapter))
        {
            SyncActiveEditorToChapter();
            _suppressFindMatchReset = true;
            try
            {
                LoadEditorChapter(match.Chapter);
            }
            finally
            {
                _suppressFindMatchReset = false;
            }
        }

        string targetText = match.IsTitle ? TransTitle : TransContent;
        if (match.Start < 0 || match.Start + match.Length > targetText.Length)
        {
            RefreshBookFindMatches(selectNearestFromIndex: 0, requestSelection: false);
            return;
        }

        string replacement = BookReplaceText;
        string updated = string.Concat(
            targetText.AsSpan(0, match.Start),
            replacement,
            targetText.AsSpan(match.Start + match.Length));

        _suppressFindMatchReset = true;
        try
        {
            if (match.IsTitle)
                TransTitle = updated;
            else
                TransContent = updated;
        }
        finally
        {
            _suppressFindMatchReset = false;
        }

        EditorDirtyText = Loc.EditorUnsavedChapter;
        RefreshBookFindMatches(
            selectNearestFromIndex: match.Start + replacement.Length,
            requestSelection: true,
            preferredChapter: match.Chapter,
            preferredIsTitle: match.IsTitle);
        ShowToast(Loc.EditorReplacedOneToast);
    }

    [RelayCommand]
    private void ReplaceAllInBook()
    {
        string query = BookFindQuery;
        if (string.IsNullOrEmpty(query) || ActiveBook is null)
            return;

        RefreshBookFindMatches(selectNearestFromIndex: -1, requestSelection: false);
        if (_bookFindMatches.Count == 0)
        {
            ShowToast(Loc.EditorReplaceNoMatchesToast);
            return;
        }

        string replacementSnapshot = BookReplaceText;
        bool matchCaseSnapshot = BookFindMatchCase;
        int totalMatches = _bookFindMatches.Count;
        int totalChapters = _bookFindMatchedChapterCount;

        OpenConfirmDialog(
            Loc.EditorReplaceAllConfirmTitle,
            Loc.FormatEditorReplaceAllConfirmMessage(totalMatches, query, replacementSnapshot, totalChapters),
            Loc.EditorReplaceAll,
            () => _ = ReplaceAllAcrossChaptersCoreAsync(query, replacementSnapshot, matchCaseSnapshot));
    }

    private async Task ReplaceAllAcrossChaptersCoreAsync(string query, string replacement, bool matchCase)
    {
        if (ActiveBook is null || string.IsNullOrEmpty(query))
            return;

        var comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        int totalReplacements = 0;
        var modifiedChapters = new List<ChapterItem>();

        foreach (var ch in ActiveBook.Chapters)
        {
            bool isActive = ReferenceEquals(ch, ActiveChapter);
            string titleSource = isActive ? TransTitle : ch.TransTitle;
            string contentSource = isActive ? TransContent : ch.TransContent;
            var (updatedTitle, titleCount) = ReplaceOccurrences(titleSource, query, replacement, comparison);
            var (updatedContent, contentCount) = ReplaceOccurrences(contentSource, query, replacement, comparison);
            int totalCount = titleCount + contentCount;
            if (totalCount == 0)
                continue;

            if (titleCount > 0)
                ch.TransTitle = updatedTitle;
            if (contentCount > 0)
                ch.TransContent = updatedContent;
            ch.Status = string.IsNullOrWhiteSpace(ch.TransContent)
                ? ChapterStatus.Untranslated
                : ChapterStatus.Edited;

            if (isActive)
            {
                _suppressFindMatchReset = true;
                _suppressEditorDirty = true;
                try
                {
                    if (titleCount > 0)
                        TransTitle = updatedTitle;
                    if (contentCount > 0)
                        TransContent = updatedContent;
                }
                finally
                {
                    _suppressEditorDirty = false;
                    _suppressFindMatchReset = false;
                }

                EditorDirtyText = Loc.EditorSaved;
            }

            totalReplacements += totalCount;
            modifiedChapters.Add(ch);
        }

        if (modifiedChapters.Count == 0)
        {
            RefreshEditorFindMatches(selectNearestFromIndex: -1, requestSelection: false);
            ShowToast(Loc.EditorReplaceNoMatchesToast);
            return;
        }

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        ActiveBook.UpdatedTimestamp = now;
        ActiveBook.UpdatedDisplay = SqliteNovelDbContextFactory.FormatTimestamp(now);

        if (_bookRepository is not null)
        {
            await _bookRepository.SaveAsync(ActiveBook);
        }
        else if (_chapterRepository is not null)
        {
            foreach (var ch in modifiedChapters)
                await _chapterRepository.SaveAsync(ActiveBook.Id, ch, now);
        }

        UpdateEditorCounts();
        NotifyEditorStatusChanged();
        RebuildChapterTree();
        UpdateStats();
        SetDirty(false, Loc.FormatEditorReplacedAllChaptersToast(totalReplacements, modifiedChapters.Count));
        RefreshBookFindMatches(selectNearestFromIndex: -1, requestSelection: false);
        if (IsFindReplaceOpen)
            RefreshEditorFindMatches(selectNearestFromIndex: -1, requestSelection: false);
        ShowToast(Loc.FormatEditorReplacedAllChaptersToast(totalReplacements, modifiedChapters.Count));
    }

    [RelayCommand]
    private async Task FormatSelectedChaptersAsync()
    {
        if (ActiveBook is null)
            return;

        int count = 0;
        foreach (var ch in ActiveBook.Chapters)
        {
            if (ch.IsSelected && !string.IsNullOrEmpty(ch.TransContent))
            {
                ch.TransContent = NovelTextFormatter.Normalize(ch.TransContent);
                if (ch.Id == ActiveChapter?.Id)
                {
                    _suppressEditorDirty = true;
                    TransContent = ch.TransContent;
                    _suppressEditorDirty = false;
                }

                count++;
            }
        }

        UpdateEditorCounts();
        await PersistActiveBookAsync();
        SetDirty(false, Loc.FormatFormatSelectedStatus(count));
        ShowToast(Loc.FormatFormatSelectedToast(count));
    }

    [RelayCommand]
    private void RequestRestoreOriginal()
    {
        OpenConfirmDialog(
            Loc.DialogRestoreOriginalTitle,
            Loc.DialogRestoreOriginalMessage,
            Loc.Restore,
            () =>
            {
                TransTitle = OrigTitle;
                TransContent = OrigContent;
                EditorDirtyText = Loc.EditorRestoredUnsaved;
                UpdateEditorCounts();
            });
    }

    [RelayCommand]
    private async Task SaveChapterAsync()
    {
        if (ActiveBook is null || ActiveChapter is null)
            return;

        ActiveChapter.TransTitle = TransTitle.Trim();
        ActiveChapter.TransContent = TransContent;
        ActiveChapter.Status = string.IsNullOrWhiteSpace(ActiveChapter.TransContent)
            ? ChapterStatus.Untranslated
            : ChapterStatus.Edited;

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        ActiveBook.UpdatedTimestamp = now;
        ActiveBook.UpdatedDisplay = SqliteNovelDbContextFactory.FormatTimestamp(now);

        if (_chapterRepository is not null)
            await _chapterRepository.SaveAsync(ActiveBook.Id, ActiveChapter, now);

        EditorDirtyText = Loc.EditorSaved;
        NotifyEditorStatusChanged();
        SetDirty(false, Loc.FormatChapterSavedStatus(ActiveChapter.DisplayTitle));
        RebuildChapterTree();
        UpdateStats();
        ShowToast(Loc.ChapterSavedToast);
    }

    [RelayCommand]
    private async Task TranslateSingleChapterAsync(CancellationToken cancellationToken)
    {
        if (ActiveBook is null || ActiveChapter is null || IsTranslatingSingle)
            return;

        if (_sidecarClient is null)
        {
            ShowToast(Loc.TranslateNoEngineToast);
            return;
        }

        if (IsLanguagePairUnsupported)
        {
            ShowToast(UnsupportedLanguagePairWarning);
            return;
        }

        var target = ActiveChapter;
        bool enableT2S = EnableT2S;
        var glossary = ActiveBook.DictionaryEntries
            .Where(e => !string.IsNullOrWhiteSpace(e.Source))
            .Select(e => new GlossaryItemDto(
                enableT2S ? TraditionalToSimplifiedConverter.Convert(e.Source) : e.Source,
                e.Target))
            .ToList();
        var (model, dtype) = GetSelectedModelAndDtype();
        string sourceText = enableT2S
            ? TraditionalToSimplifiedConverter.Convert(target.OrigContent)
            : target.OrigContent;
        string sourceTitle = enableT2S
            ? TraditionalToSimplifiedConverter.Convert(target.OrigTitle)
            : target.OrigTitle;

        IsTranslatingSingle = true;
        StatusText = Loc.FormatTranslateRunningStatus(target.OrigTitle);
        try
        {
            var result = await _sidecarClient.TranslateAsync(
                new TranslateParamsDto(
                    Text: sourceText,
                    Title: sourceTitle,
                    Model: model,
                    Dtype: dtype,
                    Glossary: glossary.Count > 0 ? glossary : null),
                cancellationToken);

            TransTitle = string.IsNullOrWhiteSpace(result.Title) ? target.OrigTitle : result.Title;
            TransContent = result.Translation;
            EditorDirtyText = Loc.EditorAiTranslatedUnsaved;
            UpdateEditorCounts();
            ShowToast(Loc.TranslateDoneToast);
            StatusText = Loc.FormatTranslateDoneStatus(target.OrigTitle, result.ElapsedMs);
        }
        catch (Exception ex) when (ex is SidecarException or OperationCanceledException)
        {
            StatusText = ex is OperationCanceledException
                ? Loc.TranslateCancelledStatus
                : Loc.FormatTranslateErrorStatus(ex.Message);
            ShowToast(Loc.FormatTranslateErrorToast(ex.Message));
        }
        finally
        {
            IsTranslatingSingle = false;
        }
    }

    private async Task PersistActiveBookAsync()
    {
        if (ActiveBook is null || _bookRepository is null)
            return;

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        ActiveBook.UpdatedTimestamp = now;
        ActiveBook.UpdatedDisplay = SqliteNovelDbContextFactory.FormatTimestamp(now);
        await _bookRepository.SaveAsync(ActiveBook);
        SetDirty(false);
    }

    private async Task PersistBookMetadataAsync()
    {
        if (ActiveBook is null || _bookRepository is null)
            return;

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        ActiveBook.UpdatedTimestamp = now;
        ActiveBook.UpdatedDisplay = SqliteNovelDbContextFactory.FormatTimestamp(now);
        await _bookRepository.UpdateMetadataAsync(ActiveBook);
        SetDirty(false);
    }

    private void ScheduleMetadataAutoSave()
    {
        if (_bookRepository is null || ActiveBook is null)
            return;

        CancelPendingMetadataAutoSave();
        var cts = new CancellationTokenSource();
        _metaAutoSaveCts = cts;
        _ = RunMetadataAutoSaveAsync(cts.Token);
    }

    private void CancelPendingMetadataAutoSave()
    {
        _metaAutoSaveCts?.Cancel();
        _metaAutoSaveCts?.Dispose();
        _metaAutoSaveCts = null;
    }

    private async Task RunMetadataAutoSaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(500, cancellationToken);
            await PersistBookMetadataAsync();
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer metadata edit or explicit Save.
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // Leave dirty flag set so the user can retry with the Save button.
        }
    }

    internal async Task CommitActiveChapterIfModifiedAsync()
    {
        if (ActiveBook is null || ActiveChapter is null)
            return;

        string trimmedTitle = TransTitle.Trim();
        bool modified = !string.Equals(ActiveChapter.TransTitle, trimmedTitle, StringComparison.Ordinal)
            || !string.Equals(ActiveChapter.TransContent, TransContent, StringComparison.Ordinal);
        if (!modified)
            return;

        ActiveChapter.TransTitle = trimmedTitle;
        ActiveChapter.TransContent = TransContent;
        ActiveChapter.Status = string.IsNullOrWhiteSpace(ActiveChapter.TransContent)
            ? ChapterStatus.Untranslated
            : ChapterStatus.Edited;

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        ActiveBook.UpdatedTimestamp = now;
        ActiveBook.UpdatedDisplay = SqliteNovelDbContextFactory.FormatTimestamp(now);

        if (_chapterRepository is not null)
            await _chapterRepository.SaveAsync(ActiveBook.Id, ActiveChapter, now);

        NotifyEditorStatusChanged();
        RebuildChapterTree();
        UpdateStats();
    }

    private void SyncMetadataFromEmpty()
    {
        _suppressMetaDirty = true;
        try
        {
            MetaTitle = string.Empty;
            MetaAuthor = string.Empty;
            SelectedMetaLanguageIndex = 0;
            MetaTags = string.Empty;
            MetaDescription = string.Empty;
            RebuildTagPills(string.Empty);
        }
        finally
        {
            _suppressMetaDirty = false;
        }
    }

    // ===== HELPERS =====

    private void SyncMetadataFromBook(BookProject book)
    {
        _suppressMetaDirty = true;
        try
        {
            MetaTitle = book.Title;
            MetaAuthor = book.Author;
            SelectedMetaLanguageIndex = book.Language switch
            {
                "zh" => 1,
                "en" => 2,
                _ => 0,
            };
            MetaTags = book.Tags;
            MetaDescription = book.Description;
            RebuildTagPills(book.Tags);
        }
        finally
        {
            _suppressMetaDirty = false;
        }
    }

    private void RebuildTagPills(string rawTags)
    {
        MetaTagPills.Clear();
        foreach (string part in rawTags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            MetaTagPills.Add(part);
    }

    private void RebuildChapterTree()
    {
        if (ActiveBook is null)
        {
            VisibleTocItems = [];
            return;
        }

        string q = ChapterSearchQuery.Trim();
        ChapterStatus? statusFilter = SelectedChapterFilterIndex switch
        {
            1 => ChapterStatus.Translated,
            2 => ChapterStatus.Untranslated,
            3 => ChapterStatus.Edited,
            _ => null,
        };

        bool hasQuery = q.Length > 0;
        bool filterByBookFind = IsBookFindReplaceOpen && !string.IsNullOrEmpty(BookFindQuery);
        var byVolume = new Dictionary<string, List<ChapterItem>>(ActiveBook.Volumes.Count, StringComparer.Ordinal);
        foreach (var vol in ActiveBook.Volumes)
            byVolume[vol.Id] = [];

        foreach (var ch in ActiveBook.Chapters)
        {
            if (statusFilter.HasValue && ch.Status != statusFilter.Value)
                continue;
            if (filterByBookFind && !_bookFindMatchedChapters.Contains(ch))
                continue;
            if (hasQuery && !ChapterMatchesQuery(ch, q, SelectedChapterSearchScopeIndex))
                continue;

            if (byVolume.TryGetValue(ch.VolumeId, out var list))
                list.Add(ch);
        }

        var rows = new List<TocRowItem>(ActiveBook.Volumes.Count + ActiveBook.Chapters.Count);
        foreach (var vol in ActiveBook.Volumes)
        {
            var matched = byVolume[vol.Id];
            vol.VisibleCount = matched.Count;
            rows.Add(TocRowItem.ForVolume(vol));

            if (!vol.IsExpanded)
                continue;

            if (matched.Count == 0)
            {
                rows.Add(TocRowItem.ForEmptyVolume());
            }
            else
            {
                foreach (var ch in matched)
                    rows.Add(TocRowItem.ForChapter(ch));
            }
        }

        VisibleTocItems = rows;
    }

    private void LoadEditorChapter(ChapterItem chapter)
    {
        if (ActiveBook is null)
            return;

        _suppressBookSync = true;
        _suppressEditorDirty = true;
        try
        {
            foreach (var ch in ActiveBook.Chapters)
                ch.IsActive = ReferenceEquals(ch, chapter);

            ActiveBook.ActiveChapterId = chapter.Id;
            ActiveChapter = chapter;
            OrigTitle = chapter.OrigTitle;
            OrigContent = chapter.OrigContent;
            TransTitle = chapter.TransTitle;
            TransContent = chapter.TransContent;
            EditorDirtyText = Loc.EditorSynced;
            UpdateEditorCounts();
            NotifyEditorStatusChanged();
            if (IsFindReplaceOpen)
                RefreshEditorFindMatches(selectNearestFromIndex: -1, requestSelection: false);
            else
                PublishEditorHighlights();
        }
        finally
        {
            _suppressEditorDirty = false;
            _suppressBookSync = false;
        }
    }

    private void ClearEditorPane()
    {
        bool previousSuppress = _suppressBookSync;
        _suppressBookSync = true;
        try
        {
            ActiveChapter = null;
        }
        finally
        {
            _suppressBookSync = previousSuppress;
        }

        _suppressEditorDirty = true;
        OrigTitle = string.Empty;
        OrigContent = string.Empty;
        TransTitle = string.Empty;
        TransContent = string.Empty;
        _suppressEditorDirty = false;
        UpdateEditorCounts();
    }

    private void NotifyEditorStatusChanged()
    {
        OnPropertyChanged(nameof(EditorStatus));
        OnPropertyChanged(nameof(EditorStatusLabel));
        OnPropertyChanged(nameof(IsEditorStatusEdited));
        OnPropertyChanged(nameof(IsEditorStatusTranslated));
        OnPropertyChanged(nameof(IsEditorStatusUntranslated));
    }

    private void UpdateEditorCounts()
    {
        int chars = OrigContent.Length;
        int words = string.IsNullOrWhiteSpace(TransContent)
            ? 0
            : TransContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

        OrigCharCountText = Loc.FormatCharCount(chars);
        TransWordCountText = Loc.FormatWordCount(words);
    }

    private static bool ChapterMatchesQuery(ChapterItem chapter, string query, int scopeIndex)
    {
        bool matchTitle = scopeIndex is 0 or 1;
        bool matchContent = scopeIndex is 0 or 2;

        if (matchTitle
            && (chapter.TransTitle.Contains(query, StringComparison.OrdinalIgnoreCase)
                || chapter.OrigTitle.Contains(query, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (matchContent
            && (chapter.TransContent.Contains(query, StringComparison.OrdinalIgnoreCase)
                || chapter.OrigContent.Contains(query, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return false;
    }

    private void RefreshEditorFindMatches(
        int selectNearestFromIndex,
        bool requestSelection,
        ChapterItem? preferredChapter = null,
        bool? preferredIsTitle = null)
    {
        _editorFindMatches.Clear();

        string query = EditorFindQuery;
        if (string.IsNullOrEmpty(query) || ActiveChapter is null)
        {
            EditorFindMatchCount = 0;
            EditorFindMatchIndex = -1;
            EditorFindStatusText = string.IsNullOrEmpty(query) ? string.Empty : Loc.EditorFindNoMatches;
            PublishEditorHighlights();
            return;
        }

        var comparison = EditorFindMatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        AddMatches(_editorFindMatches, ActiveChapter, TransTitle, query, comparison, isTitle: true);
        AddMatches(_editorFindMatches, ActiveChapter, TransContent, query, comparison, isTitle: false);

        EditorFindMatchCount = _editorFindMatches.Count;
        if (_editorFindMatches.Count == 0)
        {
            EditorFindMatchIndex = -1;
            EditorFindStatusText = Loc.EditorFindNoMatches;
            PublishEditorHighlights();
            return;
        }

        int selectedIndex = 0;
        if (selectNearestFromIndex >= 0)
        {
            int found = -1;
            if (preferredIsTitle.HasValue)
            {
                found = _editorFindMatches.FindIndex(
                    m => m.IsTitle == preferredIsTitle.Value && m.Start >= selectNearestFromIndex);
                if (found < 0 && preferredIsTitle.Value)
                    found = _editorFindMatches.FindIndex(m => !m.IsTitle);
            }
            else
            {
                found = _editorFindMatches.FindIndex(m => m.Start >= selectNearestFromIndex);
            }

            selectedIndex = found >= 0 ? found : 0;
        }
        else if (EditorFindMatchIndex >= 0 && EditorFindMatchIndex < _editorFindMatches.Count)
        {
            selectedIndex = EditorFindMatchIndex;
        }

        EditorFindMatchIndex = selectedIndex;
        UpdateEditorFindStatus();
        if (requestSelection)
            NavigateToMatch(_editorFindMatches[selectedIndex]);
        PublishEditorHighlights();
    }

    private void RefreshBookFindMatches(
        int selectNearestFromIndex,
        bool requestSelection,
        ChapterItem? preferredChapter = null,
        bool? preferredIsTitle = null)
    {
        _bookFindMatches.Clear();
        _bookFindMatchedChapters.Clear();
        _bookFindMatchedChapterCount = 0;

        string query = BookFindQuery;
        if (string.IsNullOrEmpty(query) || ActiveBook is null)
        {
            BookFindMatchCount = 0;
            BookFindMatchIndex = -1;
            BookFindStatusText = string.IsNullOrEmpty(query) ? string.Empty : Loc.EditorFindNoMatches;
            PublishEditorHighlights();
            return;
        }

        var comparison = BookFindMatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        foreach (var ch in ActiveBook.Chapters)
        {
            bool isActive = ReferenceEquals(ch, ActiveChapter);
            string titleText = isActive ? TransTitle : ch.TransTitle;
            string contentText = isActive ? TransContent : ch.TransContent;

            int before = _bookFindMatches.Count;
            AddMatches(_bookFindMatches, ch, titleText, query, comparison, isTitle: true);
            AddMatches(_bookFindMatches, ch, contentText, query, comparison, isTitle: false);

            if (_bookFindMatches.Count > before)
            {
                _bookFindMatchedChapters.Add(ch);
                _bookFindMatchedChapterCount++;
            }
        }

        BookFindMatchCount = _bookFindMatches.Count;
        if (_bookFindMatches.Count == 0)
        {
            BookFindMatchIndex = -1;
            BookFindStatusText = Loc.EditorFindNoMatches;
            PublishEditorHighlights();
            return;
        }

        int selectedIndex = 0;
        var anchorChapter = preferredChapter ?? ActiveChapter;
        if (selectNearestFromIndex >= 0 && anchorChapter is not null)
        {
            int found = -1;
            if (preferredIsTitle.HasValue)
            {
                found = _bookFindMatches.FindIndex(
                    m => ReferenceEquals(m.Chapter, anchorChapter)
                        && m.IsTitle == preferredIsTitle.Value
                        && m.Start >= selectNearestFromIndex);
                if (found < 0 && preferredIsTitle.Value)
                {
                    found = _bookFindMatches.FindIndex(
                        m => ReferenceEquals(m.Chapter, anchorChapter) && !m.IsTitle);
                }
            }
            else
            {
                found = _bookFindMatches.FindIndex(
                    m => ReferenceEquals(m.Chapter, anchorChapter) && m.Start >= selectNearestFromIndex);
            }

            if (found < 0)
            {
                int anchorOrder = ActiveBook.Chapters.IndexOf(anchorChapter);
                if (anchorOrder >= 0)
                {
                    found = _bookFindMatches.FindIndex(
                        m => ActiveBook.Chapters.IndexOf(m.Chapter) > anchorOrder);
                }
            }

            selectedIndex = found >= 0 ? found : 0;
        }
        else if (BookFindMatchIndex >= 0 && BookFindMatchIndex < _bookFindMatches.Count)
        {
            selectedIndex = BookFindMatchIndex;
        }

        BookFindMatchIndex = selectedIndex;
        UpdateBookFindStatus();
        if (requestSelection)
            NavigateToMatch(_bookFindMatches[selectedIndex]);
        PublishEditorHighlights();
    }

    private static void AddMatches(
        List<EditorFindMatch> target,
        ChapterItem chapter,
        string text,
        string query,
        StringComparison comparison,
        bool isTitle)
    {
        if (string.IsNullOrEmpty(text))
            return;

        int pos = 0;
        while ((pos = text.IndexOf(query, pos, comparison)) >= 0)
        {
            target.Add(new EditorFindMatch(chapter, pos, query.Length, isTitle));
            pos += query.Length;
        }
    }

    private void PublishEditorHighlights()
    {
        if (EditorHighlightsChanged is null && EditorTitleHighlightsChanged is null)
            return;

        if (ActiveChapter is null)
        {
            EditorHighlightsChanged?.Invoke([]);
            EditorTitleHighlightsChanged?.Invoke([]);
            return;
        }

        var bodyList = new List<(int Start, int Length, bool IsActive)>();
        var titleList = new List<(int Start, int Length, bool IsActive)>();

        if (IsFindReplaceOpen && !string.IsNullOrEmpty(EditorFindQuery) && _editorFindMatches.Count > 0)
        {
            for (int i = 0; i < _editorFindMatches.Count; i++)
            {
                var m = _editorFindMatches[i];
                var item = (m.Start, m.Length, i == EditorFindMatchIndex);
                if (m.IsTitle)
                    titleList.Add(item);
                else
                    bodyList.Add(item);
            }
        }
        else if (IsBookFindReplaceOpen && !string.IsNullOrEmpty(BookFindQuery) && _bookFindMatches.Count > 0)
        {
            for (int i = 0; i < _bookFindMatches.Count; i++)
            {
                var m = _bookFindMatches[i];
                if (!ReferenceEquals(m.Chapter, ActiveChapter))
                    continue;

                var item = (m.Start, m.Length, i == BookFindMatchIndex);
                if (m.IsTitle)
                    titleList.Add(item);
                else
                    bodyList.Add(item);
            }
        }

        EditorHighlightsChanged?.Invoke(bodyList);
        EditorTitleHighlightsChanged?.Invoke(titleList);
    }

    private void UpdateEditorFindStatus()
    {
        if (string.IsNullOrEmpty(EditorFindQuery))
        {
            EditorFindStatusText = string.Empty;
        }
        else if (EditorFindMatchCount == 0)
        {
            EditorFindStatusText = Loc.EditorFindNoMatches;
        }
        else
        {
            EditorFindStatusText = string.Create(
                CultureInfo.InvariantCulture,
                $"{EditorFindMatchIndex + 1}/{EditorFindMatchCount}");
        }
    }

    private void UpdateBookFindStatus()
    {
        if (string.IsNullOrEmpty(BookFindQuery))
        {
            BookFindStatusText = string.Empty;
        }
        else if (BookFindMatchCount == 0)
        {
            BookFindStatusText = Loc.EditorFindNoMatches;
        }
        else
        {
            BookFindStatusText = Loc.FormatEditorFindStatusAll(
                BookFindMatchIndex + 1,
                BookFindMatchCount,
                _bookFindMatchedChapterCount);
        }
    }

    private void NavigateToCurrentEditorMatch()
    {
        if (EditorFindMatchIndex < 0 || EditorFindMatchIndex >= _editorFindMatches.Count)
            return;

        NavigateToMatch(_editorFindMatches[EditorFindMatchIndex]);
    }

    private void NavigateToMatch(EditorFindMatch match)
    {
        if (!ReferenceEquals(match.Chapter, ActiveChapter))
        {
            SyncActiveEditorToChapter();
            _suppressFindMatchReset = true;
            try
            {
                LoadEditorChapter(match.Chapter);
            }
            finally
            {
                _suppressFindMatchReset = false;
            }
        }

        EditorSelectionRequested?.Invoke(match.Start, match.Length, match.IsTitle);
    }

    private void SyncActiveEditorToChapter()
    {
        if (ActiveChapter is null)
            return;

        ActiveChapter.TransTitle = TransTitle.Trim();
        ActiveChapter.TransContent = TransContent;
    }

    private static (string Updated, int Count) ReplaceOccurrences(
        string content,
        string query,
        string replacement,
        StringComparison comparison)
    {
        if (string.IsNullOrEmpty(content) || string.IsNullOrEmpty(query))
            return (content, 0);

        int first = content.IndexOf(query, 0, comparison);
        if (first < 0)
            return (content, 0);

        var sb = new System.Text.StringBuilder(content.Length);
        int cursor = 0;
        int count = 0;
        int index = first;
        while (index >= 0)
        {
            sb.Append(content, cursor, index - cursor);
            sb.Append(replacement);
            cursor = index + query.Length;
            count++;
            index = content.IndexOf(query, cursor, comparison);
        }

        sb.Append(content, cursor, content.Length - cursor);
        return (sb.ToString(), count);
    }
}
