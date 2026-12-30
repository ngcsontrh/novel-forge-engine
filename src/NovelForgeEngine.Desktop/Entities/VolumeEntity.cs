using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NovelForgeEngine.Desktop.Entities;

/// <summary>
/// SQLite table entity representing a collapsible volume (quyển) belonging to a book.
/// </summary>
[Table("Volumes")]
internal sealed class VolumeEntity
{
    /// <summary>Gets or sets the primary key identifier.</summary>
    [Key]
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the foreign key pointing to the owning <see cref="BookEntity"/>.</summary>
    public string BookId { get; set; } = string.Empty;

    /// <summary>Gets or sets the volume display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the zero-based display order inside the book.</summary>
    public int SortOrder { get; set; }

    /// <summary>Gets or sets a value indicating whether the volume node is expanded.</summary>
    public bool IsExpanded { get; set; } = true;

    /// <summary>Gets or sets the owning book navigation property.</summary>
    public BookEntity? Book { get; set; }
}
