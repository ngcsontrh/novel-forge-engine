using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Entities;

/// <summary>
/// SQLite table entity storing original and edited/translated text for a single chapter.
/// </summary>
[Table("Chapters")]
internal sealed class ChapterEntity
{
    /// <summary>Gets or sets the primary key identifier.</summary>
    [Key]
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the foreign key pointing to the owning <see cref="BookEntity"/>.</summary>
    public string BookId { get; set; } = string.Empty;

    /// <summary>Gets or sets the foreign key pointing to the owning <see cref="VolumeEntity"/>.</summary>
    public string VolumeId { get; set; } = string.Empty;

    /// <summary>Gets or sets the zero-based chapter order inside the book.</summary>
    public int SortOrder { get; set; }

    /// <summary>Gets or sets a value indicating whether the chapter is selected for export/batch actions.</summary>
    public bool IsSelected { get; set; } = true;

    /// <summary>Gets or sets the chapter translation/edit status.</summary>
    public ChapterStatus Status { get; set; } = ChapterStatus.Untranslated;

    /// <summary>Gets or sets the original source chapter title.</summary>
    public string OrigTitle { get; set; } = string.Empty;

    /// <summary>Gets or sets the original source chapter body.</summary>
    public string OrigContent { get; set; } = string.Empty;

    /// <summary>Gets or sets the edited or translated chapter title.</summary>
    public string TransTitle { get; set; } = string.Empty;

    /// <summary>Gets or sets the edited or translated chapter body.</summary>
    public string TransContent { get; set; } = string.Empty;

    /// <summary>Gets or sets the owning book navigation property.</summary>
    public BookEntity? Book { get; set; }

    /// <summary>Gets or sets the owning volume navigation property.</summary>
    public VolumeEntity? Volume { get; set; }
}
