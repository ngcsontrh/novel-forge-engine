using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NovelForgeEngine.Desktop.Entities;

/// <summary>
/// SQLite table entity storing a single <c>source=target</c> glossary mapping for a book.
/// </summary>
[Table("DictionaryEntries")]
internal sealed class DictionaryEntryEntity
{
    /// <summary>Gets or sets the auto-generated integer primary key.</summary>
    [Key]
    public int Id { get; set; }

    /// <summary>Gets or sets the foreign key pointing to the owning <see cref="BookEntity"/>.</summary>
    public string BookId { get; set; } = string.Empty;

    /// <summary>Gets or sets the zero-based entry order inside the book dictionary.</summary>
    public int SortOrder { get; set; }

    /// <summary>Gets or sets the source term.</summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>Gets or sets the target translated term.</summary>
    public string Target { get; set; } = string.Empty;

    /// <summary>Gets or sets the owning book navigation property.</summary>
    public BookEntity? Book { get; set; }
}
