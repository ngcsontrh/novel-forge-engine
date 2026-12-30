using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NovelForgeEngine.Desktop.Entities;

/// <summary>
/// SQLite table entity storing metadata and cover image bytes for an imported novel project.
/// </summary>
[Table("Books")]
internal sealed class BookEntity
{
    /// <summary>Gets or sets the primary key identifier.</summary>
    [Key]
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the book title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets the book author.</summary>
    public string Author { get; set; } = string.Empty;

    /// <summary>Gets or sets the ISO language code (<c>vi</c>, <c>zh</c>, or <c>en</c>).</summary>
    public string Language { get; set; } = "vi";

    /// <summary>Gets or sets comma-separated book tags.</summary>
    public string Tags { get; set; } = string.Empty;

    /// <summary>Gets or sets the book synopsis.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets the imported source file name.</summary>
    public string SourceFile { get; set; } = string.Empty;

    /// <summary>Gets or sets the Unix timestamp (seconds) when the book was last updated.</summary>
    public long UpdatedTimestamp { get; set; }

    /// <summary>Gets or sets the identifier of the chapter last opened in the editor.</summary>
    public string ActiveChapterId { get; set; } = string.Empty;

    /// <summary>Gets or sets the raw cover image bytes, if attached by the user.</summary>
    public byte[]? CoverBytes { get; set; }

    /// <summary>Gets or sets the cover image width in pixels (<c>0</c> when absent).</summary>
    public int CoverWidth { get; set; }

    /// <summary>Gets or sets the cover image height in pixels (<c>0</c> when absent).</summary>
    public int CoverHeight { get; set; }

    /// <summary>Gets or sets the original cover image bytes extracted at import time.</summary>
    public byte[]? OriginalCoverBytes { get; set; }

    /// <summary>Gets or sets the original cover image width in pixels (<c>0</c> when absent).</summary>
    public int OriginalCoverWidth { get; set; }

    /// <summary>Gets or sets the original cover image height in pixels (<c>0</c> when absent).</summary>
    public int OriginalCoverHeight { get; set; }

    /// <summary>Gets or sets the ordered volumes belonging to this book.</summary>
    public ICollection<VolumeEntity> Volumes { get; set; } = [];

    /// <summary>Gets or sets the ordered chapters belonging to this book.</summary>
    public ICollection<ChapterEntity> Chapters { get; set; } = [];

    /// <summary>Gets or sets the translation dictionary entries belonging to this book.</summary>
    public ICollection<DictionaryEntryEntity> DictionaryEntries { get; set; } = [];

    /// <summary>Gets or sets the edit history snapshots associated with this book.</summary>
    public ICollection<HistoryEntryEntity> HistoryEntries { get; set; } = [];
}
