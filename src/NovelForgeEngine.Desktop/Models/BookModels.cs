using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using NovelForgeEngine.Desktop.Localization;

namespace NovelForgeEngine.Desktop.Models;

/// <summary>
/// Represents a single chapter inside a book volume.
/// </summary>
internal sealed partial class ChapterItem : ObservableObject
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ChapterItem"/> class.
    /// </summary>
    /// <param name="id">Unique chapter identifier.</param>
    /// <param name="volumeId">Owning volume identifier.</param>
    /// <param name="isSelected">Whether the chapter is selected for export/batch actions.</param>
    /// <param name="status">Initial translation status.</param>
    /// <param name="origTitle">Original source chapter title.</param>
    /// <param name="origContent">Original source chapter body.</param>
    /// <param name="transTitle">Translated chapter title.</param>
    /// <param name="transContent">Translated chapter body.</param>
    public ChapterItem(
        string id,
        string volumeId,
        bool isSelected,
        ChapterStatus status,
        string origTitle,
        string origContent,
        string transTitle,
        string transContent)
    {
        Id = id;
        VolumeId = volumeId;
        IsSelected = isSelected;
        Status = status;
        OrigTitle = origTitle;
        OrigContent = origContent;
        TransTitle = transTitle;
        TransContent = transContent;
    }

    /// <summary>Gets the chapter identifier.</summary>
    public string Id { get; }

    /// <summary>Gets the owning volume identifier.</summary>
    public string VolumeId { get; }

    /// <summary>Gets or sets a value indicating whether this chapter is checked for export and batch translation.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Gets or sets the chapter translation/edit status.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusLabel))]
    [NotifyPropertyChangedFor(nameof(IsEdited))]
    [NotifyPropertyChangedFor(nameof(IsTranslated))]
    [NotifyPropertyChangedFor(nameof(IsUntranslated))]
    public partial ChapterStatus Status { get; set; }

    /// <summary>Gets or sets the original source title.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayTitle))]
    [NotifyPropertyChangedFor(nameof(SubTitle))]
    public partial string OrigTitle { get; set; }

    /// <summary>Gets or sets the original source content.</summary>
    [ObservableProperty]
    public partial string OrigContent { get; set; }

    /// <summary>Gets or sets the translated title.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayTitle))]
    [NotifyPropertyChangedFor(nameof(SubTitle))]
    public partial string TransTitle { get; set; }

    /// <summary>Gets or sets the translated content.</summary>
    [ObservableProperty]
    public partial string TransContent { get; set; }

    /// <summary>Gets or sets a value indicating whether this chapter is currently open in the editor.</summary>
    [ObservableProperty]
    public partial bool IsActive { get; set; }

    /// <summary>Gets the title shown in lists and pickers (translated if available, otherwise original).</summary>
    public string DisplayTitle => string.IsNullOrWhiteSpace(TransTitle) ? OrigTitle : TransTitle;

    /// <summary>Gets the secondary line shown in the chapter tree.</summary>
    public string SubTitle =>
        Status == ChapterStatus.Untranslated
        || string.IsNullOrWhiteSpace(TransTitle)
        || string.Equals(TransTitle, OrigTitle, StringComparison.Ordinal)
            ? Status == ChapterStatus.Untranslated ? "Chưa dịch" : "Chỉnh sửa từ bản gốc"
            : OrigTitle;

    /// <summary>Gets the Vietnamese status badge text.</summary>
    public string StatusLabel => Status switch
    {
        ChapterStatus.Edited => "Đã sửa",
        ChapterStatus.Translated => "Đã dịch",
        _ => "Chưa dịch",
    };

    /// <summary>Gets a value indicating whether the chapter status is <see cref="ChapterStatus.Edited"/>.</summary>
    public bool IsEdited => Status == ChapterStatus.Edited;

    /// <summary>Gets a value indicating whether the chapter status is <see cref="ChapterStatus.Translated"/>.</summary>
    public bool IsTranslated => Status == ChapterStatus.Translated;

    /// <summary>Gets a value indicating whether the chapter status is <see cref="ChapterStatus.Untranslated"/>.</summary>
    public bool IsUntranslated => Status == ChapterStatus.Untranslated;

    /// <summary>
    /// Creates a deep copy of this chapter.
    /// </summary>
    public ChapterItem Clone() =>
        new(Id, VolumeId, IsSelected, Status, OrigTitle, OrigContent, TransTitle, TransContent);
}

/// <summary>
/// Represents a collapsible volume (quyển) grouping chapters.
/// </summary>
internal sealed partial class VolumeItem : ObservableObject
{
    /// <summary>
    /// Initializes a new instance of the <see cref="VolumeItem"/> class.
    /// </summary>
    /// <param name="id">Volume identifier.</param>
    /// <param name="name">Display name.</param>
    /// <param name="isExpanded">Initial expanded state.</param>
    public VolumeItem(string id, string name, bool isExpanded = true)
    {
        Id = id;
        Name = name;
        IsExpanded = isExpanded;
    }

    /// <summary>Gets the volume identifier.</summary>
    public string Id { get; }

    /// <summary>Gets the volume display name.</summary>
    public string Name { get; }

    /// <summary>Gets or sets a value indicating whether the volume is expanded in the tree.</summary>
    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    /// <summary>Gets the filtered chapters currently visible under this volume.</summary>
    public ObservableCollection<ChapterItem> VisibleChapters { get; } = [];

    /// <summary>Gets or sets the count of visible chapters in this volume.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoVisibleChapters))]
    public partial int VisibleCount { get; set; }

    /// <summary>Gets a value indicating whether no chapters match the current filter in this volume.</summary>
    public bool HasNoVisibleChapters => VisibleCount == 0;
}

/// <summary>
/// Represents a novel project in the desktop library.
/// </summary>
internal sealed partial class BookProject : ObservableObject
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BookProject"/> class.
    /// </summary>
    public BookProject(
        string id,
        string title,
        string author,
        string language,
        string tags,
        string description,
        string sourceFile,
        string updatedDisplay,
        long updatedTimestamp,
        int displayChapterCount,
        bool hasCover,
        Bitmap? coverBitmap,
        ObservableCollection<VolumeItem> volumes,
        ObservableCollection<ChapterItem> chapters,
        string activeChapterId,
        IEnumerable<DictionaryEntryItem>? dictionaryEntries = null,
        byte[]? coverBytes = null,
        int coverWidth = 0,
        int coverHeight = 0,
        byte[]? originalCoverBytes = null,
        int originalCoverWidth = 0,
        int originalCoverHeight = 0)
    {
        Id = id;
        Title = title;
        Author = author;
        Language = language;
        Tags = tags;
        Description = description;
        SourceFile = sourceFile;
        UpdatedDisplay = updatedDisplay;
        UpdatedTimestamp = updatedTimestamp;
        ChapterCount = displayChapterCount;
        HasCover = hasCover;
        CoverWidth = coverWidth;
        CoverHeight = coverHeight;
        CoverBitmap = coverBitmap;
        CoverBytes = coverBytes;
        OriginalCoverBytes = originalCoverBytes;
        OriginalCoverWidth = originalCoverWidth;
        OriginalCoverHeight = originalCoverHeight;
        Volumes = volumes;
        Chapters = chapters;
        ActiveChapterId = activeChapterId;
        DictionaryEntries = dictionaryEntries is null
            ? []
            : new ObservableCollection<DictionaryEntryItem>(dictionaryEntries);
    }

    /// <summary>Gets the unique book identifier.</summary>
    public string Id { get; }

    /// <summary>Gets or sets the book title.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoverInitial))]
    [NotifyPropertyChangedFor(nameof(ExportOptionLabel))]
    public partial string Title { get; set; }

    /// <summary>Gets or sets the book author.</summary>
    [ObservableProperty]
    public partial string Author { get; set; }

    /// <summary>Gets or sets the dc:language code (<c>vi</c>, <c>zh</c>, <c>en</c>).</summary>
    [ObservableProperty]
    public partial string Language { get; set; }

    /// <summary>Gets or sets comma-separated tags.</summary>
    [ObservableProperty]
    public partial string Tags { get; set; }

    /// <summary>Gets or sets the book synopsis.</summary>
    [ObservableProperty]
    public partial string Description { get; set; }

    /// <summary>Gets or sets the imported source EPUB file name.</summary>
    [ObservableProperty]
    public partial string SourceFile { get; set; }

    /// <summary>Gets or sets the formatted last-updated date string.</summary>
    [ObservableProperty]
    public partial string UpdatedDisplay { get; set; }

    /// <summary>Gets or sets the Unix timestamp used for sorting.</summary>
    [ObservableProperty]
    public partial long UpdatedTimestamp { get; set; }

    /// <summary>Gets or sets the displayed chapter count in library cards.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChapterCountText))]
    [NotifyPropertyChangedFor(nameof(ExportOptionLabel))]
    public partial int ChapterCount { get; set; }

    /// <summary>Gets or sets a value indicating whether the book currently has a cover image.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPlaceholderCover))]
    [NotifyPropertyChangedFor(nameof(CoverDimLabel))]
    [NotifyPropertyChangedFor(nameof(HasCoverDimensions))]
    public partial bool HasCover { get; set; }

    /// <summary>Gets or sets the cover image width in pixels (<c>0</c> when absent).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoverDimLabel))]
    [NotifyPropertyChangedFor(nameof(HasCoverDimensions))]
    public partial int CoverWidth { get; set; }

    /// <summary>Gets or sets the cover image height in pixels (<c>0</c> when absent).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoverDimLabel))]
    [NotifyPropertyChangedFor(nameof(HasCoverDimensions))]
    public partial int CoverHeight { get; set; }

    /// <summary>Gets a value indicating whether valid cover dimensions are available.</summary>
    public bool HasCoverDimensions => HasCover && CoverWidth > 0 && CoverHeight > 0;

    /// <summary>Gets the formatted cover dimensions badge label for the UI.</summary>
    public string CoverDimLabel =>
        HasCover && CoverWidth > 0 && CoverHeight > 0
            ? $"{CoverWidth}×{CoverHeight}"
            : "Trống";

    /// <summary>Gets or sets the decoded cover image bitmap, if present.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPlaceholderCover))]
    public partial Bitmap? CoverBitmap { get; set; }

    /// <summary>Gets or sets the raw persisted cover image bytes.</summary>
    public byte[]? CoverBytes { get; set; }

    /// <summary>Gets or sets the original cover image bytes extracted when the book was imported.</summary>
    public byte[]? OriginalCoverBytes { get; set; }

    /// <summary>Gets or sets the original cover image width in pixels (<c>0</c> when absent).</summary>
    public int OriginalCoverWidth { get; set; }

    /// <summary>Gets or sets the original cover image height in pixels (<c>0</c> when absent).</summary>
    public int OriginalCoverHeight { get; set; }

    /// <summary>Gets or sets a value indicating whether this book is currently open in the workspace.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateBadgeText))]
    public partial bool IsActive { get; set; }

    /// <summary>Gets or sets the active chapter ID inside this book.</summary>
    [ObservableProperty]
    public partial string ActiveChapterId { get; set; }

    /// <summary>Gets the volumes belonging to this book.</summary>
    public ObservableCollection<VolumeItem> Volumes { get; }

    /// <summary>Gets the chapters belonging to this book.</summary>
    public ObservableCollection<ChapterItem> Chapters { get; }

    /// <summary>Gets the translation dictionary entries belonging to this book.</summary>
    public ObservableCollection<DictionaryEntryItem> DictionaryEntries { get; }

    /// <summary>Gets a value indicating whether to render the fallback letter cover.</summary>
    public bool ShowPlaceholderCover => !HasCover || CoverBitmap is null;

    /// <summary>Gets the single uppercase initial shown on placeholder covers.</summary>
    public string CoverInitial => string.IsNullOrWhiteSpace(Title) ? "N" : Title[..1].ToUpperInvariant();

    /// <summary>Gets the badge label displayed on library cards.</summary>
    public string StateBadgeText => IsActive ? "Đang mở" : "Đã lưu";

    /// <summary>Gets the formatted chapter count string.</summary>
    public string ChapterCountText => $"{ChapterCount} chương";

    /// <summary>Gets the formatted updated suffix string.</summary>
    public string UpdatedSuffix => $"· {UpdatedDisplay}";

    /// <summary>Gets the label shown inside the export book switcher.</summary>
    public string ExportOptionLabel => $"{Title} ({ChapterCount} ch.)";
}

/// <summary>
/// Represents a single <c>source=target</c> term mapping in a book's translation dictionary.
/// </summary>
internal sealed partial class DictionaryEntryItem : ObservableObject
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DictionaryEntryItem"/> class.
    /// </summary>
    /// <param name="source">Source term (e.g., Chinese).</param>
    /// <param name="target">Target translation term (e.g., Vietnamese).</param>
    public DictionaryEntryItem(string source, string target)
    {
        Source = source;
        Target = target;
    }

    /// <summary>Gets or sets the source term.</summary>
    [ObservableProperty]
    public partial string Source { get; set; }

    /// <summary>Gets or sets the target translated term.</summary>
    [ObservableProperty]
    public partial string Target { get; set; }
}

/// <summary>
/// Represents a saved edition snapshot in the local history table.
/// </summary>
internal sealed record HistoryEntry(
    string Id,
    string Title,
    string Source,
    int Chapters,
    string Date,
    string? BookId = null)
{
    /// <summary>Gets the formatted chapter count cell text.</summary>
    public string ChaptersLabel => $"{Chapters} chương";
}

/// <summary>
/// Represents a single entry in the AI translation log console.
/// </summary>
internal sealed record TranslationLogEntry(string Timestamp, string Message, string Level)
{
    /// <summary>Gets the formatted console line.</summary>
    public string FormattedLine => $"[{Timestamp}] {Message}";

    /// <summary>Gets a value indicating whether this entry is a success log.</summary>
    public bool IsOk => string.Equals(Level, "ok", StringComparison.Ordinal);

    /// <summary>Gets a value indicating whether this entry is an informational log.</summary>
    public bool IsInfo => string.Equals(Level, "info", StringComparison.Ordinal);

    /// <summary>Gets a value indicating whether this entry is a warning log.</summary>
    public bool IsWarn => string.Equals(Level, "warn", StringComparison.Ordinal);
}

/// <summary>
/// Flattened row item rendered inside the virtualized table-of-contents <c>ListBox</c>.
/// </summary>
internal sealed class TocRowItem
{
    private TocRowItem(VolumeItem? volume, ChapterItem? chapter, bool isEmptyNotice)
    {
        Volume = volume;
        Chapter = chapter;
        IsEmptyNotice = isEmptyNotice;
    }

    /// <summary>Gets the volume item when <see cref="IsVolume"/> is <see langword="true"/>.</summary>
    public VolumeItem? Volume { get; }

    /// <summary>Gets the chapter item when <see cref="IsChapter"/> is <see langword="true"/>.</summary>
    public ChapterItem? Chapter { get; }

    /// <summary>Gets a value indicating whether this row renders a volume header.</summary>
    public bool IsVolume => Volume is not null;

    /// <summary>Gets a value indicating whether this row renders a chapter entry.</summary>
    public bool IsChapter => Chapter is not null;

    /// <summary>Gets a value indicating whether this row renders an empty-filter notice.</summary>
    public bool IsEmptyNotice { get; }

    /// <summary>Creates a volume header row.</summary>
    /// <param name="volume">Volume model.</param>
    public static TocRowItem ForVolume(VolumeItem volume) => new(volume, null, false);

    /// <summary>Creates a chapter row.</summary>
    /// <param name="chapter">Chapter model.</param>
    public static TocRowItem ForChapter(ChapterItem chapter) => new(null, chapter, false);

    /// <summary>Creates an empty-volume filter notice row.</summary>
    public static TocRowItem ForEmptyVolume() => new(null, null, true);
}

/// <summary>
/// Represents a downloadable ONNX model variant and its local installation state.
/// </summary>
internal sealed partial class ModelVariantItem : ObservableObject
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ModelVariantItem"/> class.
    /// </summary>
    /// <param name="modelId">Model preset identifier (e.g. <c>hachimi60</c>).</param>
    /// <param name="dtype">Precision identifier (e.g. <c>int8</c> or <c>fp32</c>).</param>
    /// <param name="displayName">Display name shown in the catalog list.</param>
    /// <param name="dtypeLabel">Uppercase precision badge text.</param>
    /// <param name="hint">Short size/quality hint.</param>
    public ModelVariantItem(
        string modelId,
        string dtype,
        string displayName,
        string dtypeLabel,
        string hint)
    {
        ModelId = modelId;
        Dtype = dtype;
        DisplayName = displayName;
        DtypeLabel = dtypeLabel;
        Hint = hint;
    }

    /// <summary>Gets the model preset identifier.</summary>
    public string ModelId { get; }

    /// <summary>Gets the ONNX precision identifier.</summary>
    public string Dtype { get; }

    /// <summary>Gets the human-readable model name.</summary>
    public string DisplayName { get; }

    /// <summary>Gets the precision badge label.</summary>
    public string DtypeLabel { get; }

    /// <summary>Gets or sets the short hint describing speed/quality tradeoff.</summary>
    [ObservableProperty]
    public partial string Hint { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether all files for this variant exist locally.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusLabel))]
    [NotifyPropertyChangedFor(nameof(ActionLabel))]
    public partial bool IsInstalled { get; set; }

    private string _installedLabel = "Đã cài";
    private string _notInstalledLabel = "Chưa cài";
    private string _redownloadLabel = "Tải lại";
    private string _downloadLabel = "Tải về";

    /// <summary>Gets the localized installation status text.</summary>
    public string StatusLabel => IsInstalled ? _installedLabel : _notInstalledLabel;

    /// <summary>Gets the localized download button text.</summary>
    public string ActionLabel => IsInstalled ? _redownloadLabel : _downloadLabel;

    /// <summary>
    /// Updates localized display labels for this model variant.
    /// </summary>
    /// <param name="loc">Active localization strings instance.</param>
    public void ApplyLocalization(AppStrings loc)
    {
        ArgumentNullException.ThrowIfNull(loc);
        string localizedHint = loc.GetModelHint(ModelId, Dtype);
        if (!string.IsNullOrEmpty(localizedHint))
            Hint = localizedHint;

        _installedLabel = loc.ModelInstalled;
        _notInstalledLabel = loc.ModelNotInstalled;
        _redownloadLabel = loc.ModelRedownload;
        _downloadLabel = loc.ModelDownload;
        OnPropertyChanged(nameof(StatusLabel));
        OnPropertyChanged(nameof(ActionLabel));
    }
}
