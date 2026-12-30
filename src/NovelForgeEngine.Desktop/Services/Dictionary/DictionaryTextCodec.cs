using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Services.Dictionary;

/// <summary>
/// Serializes and parses translation dictionary entries in <c>source=target</c> raw text format.
/// </summary>
internal static class DictionaryTextCodec
{
    /// <summary>
    /// Formats dictionary entries into newline-separated <c>source=target</c> lines.
    /// </summary>
    /// <param name="entries">Dictionary entries to serialize.</param>
    /// <returns>Formatted raw dictionary text.</returns>
    public static string FormatRaw(IEnumerable<DictionaryEntryItem> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return string.Join(
            '\n',
            entries
                .Where(e => !string.IsNullOrWhiteSpace(e.Source))
                .Select(e => $"{e.Source.Trim()}={e.Target.Trim()}"));
    }

    /// <summary>
    /// Parses raw <c>source=target</c> lines into dictionary entries, skipping blanks and <c>#</c> comments.
    /// </summary>
    /// <param name="raw">Raw dictionary text.</param>
    /// <returns>Parsed list of dictionary entries.</returns>
    public static List<DictionaryEntryItem> ParseRaw(string? raw)
    {
        var result = new List<DictionaryEntryItem>();
        if (string.IsNullOrWhiteSpace(raw))
            return result;

        string unified = raw.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        foreach (string line in unified.Split('\n'))
        {
            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
                continue;

            int eq = trimmed.IndexOf('=');
            if (eq <= 0)
                continue;

            string source = trimmed[..eq].Trim();
            string target = trimmed[(eq + 1)..].Trim();
            if (source.Length > 0)
                result.Add(new DictionaryEntryItem(source, target));
        }

        return result;
    }
}
