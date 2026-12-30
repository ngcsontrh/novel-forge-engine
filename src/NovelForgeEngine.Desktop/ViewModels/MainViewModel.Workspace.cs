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
    }

    partial void OnTransContentChanged(string value)
    {
        UpdateEditorCounts();
        if (!_suppressEditorDirty)
            EditorDirtyText = Loc.EditorUnsavedChapter;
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
        var glossary = ActiveBook.DictionaryEntries
            .Where(e => !string.IsNullOrWhiteSpace(e.Source))
            .Select(e => new GlossaryItemDto(e.Source, e.Target))
            .ToList();
        var (model, dtype) = GetSelectedModelAndDtype();

        IsTranslatingSingle = true;
        StatusText = Loc.FormatTranslateRunningStatus(target.OrigTitle);
        try
        {
            var result = await _sidecarClient.TranslateAsync(
                new TranslateParamsDto(
                    Text: target.OrigContent,
                    Title: target.OrigTitle,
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
        var byVolume = new Dictionary<string, List<ChapterItem>>(ActiveBook.Volumes.Count, StringComparer.Ordinal);
        foreach (var vol in ActiveBook.Volumes)
            byVolume[vol.Id] = [];

        foreach (var ch in ActiveBook.Chapters)
        {
            if (statusFilter.HasValue && ch.Status != statusFilter.Value)
                continue;
            if (hasQuery
                && !ch.TransTitle.Contains(q, StringComparison.OrdinalIgnoreCase)
                && !ch.OrigTitle.Contains(q, StringComparison.OrdinalIgnoreCase))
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
}
