using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Mock;
using NovelForgeEngine.Desktop.Services.Text;

namespace NovelForgeEngine.Desktop.ViewModels;

internal sealed partial class MainViewModel
{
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

    /// <summary>Gets the volumes and their filtered visible chapters.</summary>
    public ObservableCollection<VolumeItem> VisibleVolumes { get; } = [];

    /// <summary>Gets all chapters in the active book for the editor dropdown selector.</summary>
    public ObservableCollection<ChapterItem> ActiveChapters { get; } = [];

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

    /// <summary>Gets or sets a value indicating whether E-Ink preview mode is enabled for the cover.</summary>
    [ObservableProperty]
    public partial bool IsEinkPreview { get; set; }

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
    public partial string OrigCharCountText { get; set; } = "0 ký tự";

    /// <summary>Gets or sets the editable word count footer label.</summary>
    [ObservableProperty]
    public partial string TransWordCountText { get; set; } = "0 từ";

    /// <summary>Gets or sets the editor dirty sync indicator text.</summary>
    [ObservableProperty]
    public partial string EditorDirtyText { get; set; } = "Đã đồng bộ";

    /// <summary>Gets or sets a value indicating whether a single-chapter AI translation simulation is running.</summary>
    [ObservableProperty]
    public partial bool IsTranslatingSingle { get; set; }

    /// <summary>Gets the current chapter status.</summary>
    public ChapterStatus EditorStatus => ActiveChapter?.Status ?? ChapterStatus.Untranslated;

    /// <summary>Gets the current chapter status badge label.</summary>
    public string EditorStatusLabel => ActiveChapter?.StatusLabel ?? "Chưa dịch";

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
    }

    partial void OnMetaAuthorChanged(string value)
    {
        if (_suppressMetaDirty || ActiveBook is null)
            return;

        ActiveBook.Author = value;
        UpdateStats();
        SetDirty(true);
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
    }

    partial void OnMetaTagsChanged(string value)
    {
        RebuildTagPills(value);
        if (_suppressMetaDirty || ActiveBook is null)
            return;

        ActiveBook.Tags = value;
        SetDirty(true);
    }

    partial void OnMetaDescriptionChanged(string value)
    {
        if (_suppressMetaDirty || ActiveBook is null)
            return;

        ActiveBook.Description = value;
        SetDirty(true);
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
            EditorDirtyText = "Chưa lưu chương";
    }

    partial void OnTransContentChanged(string value)
    {
        UpdateEditorCounts();
        if (!_suppressEditorDirty)
            EditorDirtyText = "Chưa lưu chương";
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
    private static void ToggleVolume(VolumeItem? volume)
    {
        if (volume is not null)
            volume.IsExpanded = !volume.IsExpanded;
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
            "Xóa chương",
            $"Xóa chương \"{chapter.DisplayTitle}\" khỏi danh sách?",
            "Xóa",
            () =>
            {
                ActiveBook.Chapters.Remove(chapter);
                ActiveBook.ChapterCount = ActiveBook.Chapters.Count;
                ActiveChapters.Remove(chapter);
                if (ActiveChapter?.Id == chapter.Id)
                {
                    var next = ActiveBook.Chapters.FirstOrDefault();
                    if (next is not null)
                        LoadEditorChapter(next);
                    else
                        ClearEditorPane();
                }

                SetDirty(true, $"Đã xóa chương \"{chapter.DisplayTitle}\".");
                RebuildChapterTree();
                UpdateStats();
                ShowToast("Đã xóa chương khỏi danh sách.");
            });
    }

    // ===== METADATA & COVER COMMANDS =====

    /// <summary>
    /// Replaces the active book's cover image from a local file path.
    /// </summary>
    /// <param name="filePath">Local image file path.</param>
    public void UpdateCoverFromFile(string filePath)
    {
        if (ActiveBook is null || string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return;

        using var stream = File.OpenRead(filePath);
        var bitmap = new Bitmap(stream);
        ActiveBook.CoverBitmap = bitmap;
        ActiveBook.HasCover = true;
        ActiveBook.CoverDimLabel = $"{bitmap.PixelSize.Width}×{bitmap.PixelSize.Height}";
        SetDirty(true);
        UpdateExportSummary();
        ShowToast("Đã cập nhật ảnh bìa mới.");
    }

    [RelayCommand]
    private void RequestRemoveCover()
    {
        if (ActiveBook is null)
            return;

        OpenConfirmDialog(
            "Xóa ảnh bìa",
            "Gỡ ảnh bìa khỏi bản xuất hiện tại?",
            "Xóa ảnh",
            () =>
            {
                ActiveBook.CoverBitmap = null;
                ActiveBook.HasCover = false;
                ActiveBook.CoverDimLabel = "Trống";
                SetDirty(true);
                UpdateExportSummary();
                ShowToast("Đã xóa ảnh bìa.");
            });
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
        EditorDirtyText = "Đã định dạng (chưa lưu)";
        UpdateEditorCounts();
        ShowToast("Đã chuẩn hóa ngoặc kép, khoảng trắng và ngắt dòng.");
    }

    [RelayCommand]
    private void FormatSelectedChapters()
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
        SetDirty(true, $"Đã chuẩn hóa {count} chương đã chọn.");
        ShowToast($"Đã chuẩn hóa dấu ngoặc kép & khoảng trắng cho {count} chương.");
    }

    [RelayCommand]
    private void RequestRestoreOriginal()
    {
        OpenConfirmDialog(
            "Khôi phục bản gốc",
            "Thay thế nội dung khung biên tập bằng văn bản gốc?",
            "Khôi phục",
            () =>
            {
                TransTitle = OrigTitle;
                TransContent = OrigContent;
                EditorDirtyText = "Đã khôi phục (chưa lưu)";
                UpdateEditorCounts();
            });
    }

    [RelayCommand]
    private void SaveChapter()
    {
        if (ActiveChapter is null)
            return;

        ActiveChapter.TransTitle = TransTitle.Trim();
        ActiveChapter.TransContent = TransContent;
        ActiveChapter.Status = string.IsNullOrWhiteSpace(ActiveChapter.TransContent)
            ? ChapterStatus.Untranslated
            : ChapterStatus.Edited;

        EditorDirtyText = "Đã lưu";
        NotifyEditorStatusChanged();
        SetDirty(true, $"Đã lưu chương \"{ActiveChapter.DisplayTitle}\".");
        RebuildChapterTree();
        UpdateStats();
        ShowToast("Đã lưu nội dung chương.");
    }

    [RelayCommand]
    private async Task TranslateSingleChapterAsync()
    {
        if (ActiveChapter is null || IsTranslatingSingle)
            return;

        var target = ActiveChapter;
        IsTranslatingSingle = true;
        StatusText = $"Đang dịch chương: {target.OrigTitle}…";
        try
        {
            await Task.Delay(350);
            var draft = MockNovelData.GetOrCreateAiDraft(target);
            TransTitle = draft.Title;
            TransContent = draft.Content;
            EditorDirtyText = "Vừa dịch AI (bấm Lưu)";
            UpdateEditorCounts();
            ShowToast("Đã dịch xong chương bằng AI.");
            StatusText = $"Đã dịch chương: {target.OrigTitle}.";
        }
        finally
        {
            IsTranslatingSingle = false;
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
        VisibleVolumes.Clear();
        if (ActiveBook is null)
            return;

        string q = ChapterSearchQuery.Trim();
        ChapterStatus? statusFilter = SelectedChapterFilterIndex switch
        {
            1 => ChapterStatus.Translated,
            2 => ChapterStatus.Untranslated,
            3 => ChapterStatus.Edited,
            _ => null,
        };

        foreach (var vol in ActiveBook.Volumes)
        {
            vol.VisibleChapters.Clear();
            foreach (var ch in ActiveBook.Chapters)
            {
                if (ch.VolumeId != vol.Id)
                    continue;
                if (statusFilter.HasValue && ch.Status != statusFilter.Value)
                    continue;
                if (q.Length > 0
                    && !ch.TransTitle.Contains(q, StringComparison.OrdinalIgnoreCase)
                    && !ch.OrigTitle.Contains(q, StringComparison.OrdinalIgnoreCase))
                    continue;

                vol.VisibleChapters.Add(ch);
            }

            vol.VisibleCount = vol.VisibleChapters.Count;
            VisibleVolumes.Add(vol);
        }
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
            EditorDirtyText = "Đã đồng bộ";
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
        _suppressBookSync = true;
        ActiveChapter = null;
        _suppressBookSync = false;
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

        OrigCharCountText = $"{chars.ToString("N0", ViCulture)} ký tự";
        TransWordCountText = $"{words.ToString("N0", ViCulture)} từ";
    }
}
