using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NovelForgeEngine.Desktop.Entities;

/// <summary>
/// SQLite table entity storing saved edition history snapshots.
/// </summary>
[Table("HistoryEntries")]
internal sealed class HistoryEntryEntity
{
    /// <summary>Gets or sets the primary key identifier.</summary>
    [Key]
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional foreign key pointing to the associated <see cref="BookEntity"/>.</summary>
    public string? BookId { get; set; }

    /// <summary>Gets or sets the snapshot display title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets the source format badge (e.g. <c>EPUB</c>, <c>MOBI</c>, <c>AZW3</c>).</summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>Gets or sets the chapter count included in the snapshot.</summary>
    public int Chapters { get; set; }

    /// <summary>Gets or sets the Unix timestamp (seconds) when the snapshot was recorded.</summary>
    public long CreatedTimestamp { get; set; }

    /// <summary>Gets or sets the Zstandard-compressed UTF-8 JSON snapshot (excluding <c>OrigContent</c>).</summary>
    public byte[]? SnapshotData { get; set; }

    /// <summary>Gets or sets the associated book navigation property.</summary>
    public BookEntity? Book { get; set; }
}
