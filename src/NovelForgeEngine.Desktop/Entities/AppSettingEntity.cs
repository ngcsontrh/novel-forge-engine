using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NovelForgeEngine.Desktop.Entities;

/// <summary>
/// SQLite key-value table entity storing persisted desktop application settings.
/// </summary>
[Table("AppSettings")]
internal sealed class AppSettingEntity
{
    /// <summary>Gets or sets the unique setting key.</summary>
    [Key]
    public string Key { get; set; } = string.Empty;

    /// <summary>Gets or sets the serialized setting value (invariant culture).</summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>Gets or sets the Unix timestamp (seconds) when this setting was last updated.</summary>
    public long UpdatedTimestamp { get; set; }
}
