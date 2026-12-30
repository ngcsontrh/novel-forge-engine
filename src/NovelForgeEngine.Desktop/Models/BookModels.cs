using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;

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
        string coverDimLabel,
        Bitmap? coverBitmap,
        ObservableCollection<VolumeItem> volumes,
        ObservableCollection<ChapterItem> chapters,
        string activeChapterId,
        IEnumerable<DictionaryEntryItem>? dictionaryEntries = null)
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
        CoverDimLabel = coverDimLabel;
        CoverBitmap = coverBitmap;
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
    public partial bool HasCover { get; set; }

    /// <summary>Gets or sets the cover dimensions badge label.</summary>
    [ObservableProperty]
    public partial string CoverDimLabel { get; set; }

    /// <summary>Gets or sets the decoded cover image bitmap, if present.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPlaceholderCover))]
    public partial Bitmap? CoverBitmap { get; set; }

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
internal sealed record HistoryEntry(string Id, string Title, string Source, int Chapters, string Date)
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
/// Represents a pre-generated mock AI draft translation for a chapter.
/// </summary>
internal sealed record AiDraft(string Title, string Content);
