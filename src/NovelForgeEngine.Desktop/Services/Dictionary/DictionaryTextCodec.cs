using System.Text;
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

        var sb = new StringBuilder();
        if (entries is ICollection<DictionaryEntryItem> collection)
            sb.EnsureCapacity(collection.Count * 24);

        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Source))
                continue;

            if (sb.Length > 0)
                sb.Append('\n');

            sb.Append(entry.Source.AsSpan().Trim());
            sb.Append('=');
            sb.Append(entry.Target.AsSpan().Trim());
        }

        return sb.ToString();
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

        ReadOnlySpan<char> remaining = raw.AsSpan();
        while (!remaining.IsEmpty)
        {
            int lf = remaining.IndexOf('\n');
            ReadOnlySpan<char> line;
            if (lf >= 0)
            {
                line = remaining[..lf];
                remaining = remaining[(lf + 1)..];
            }
            else
            {
                line = remaining;
                remaining = ReadOnlySpan<char>.Empty;
            }

            int cr = line.IndexOf('\r');
            if (cr >= 0)
            {
                // Handle rare bare '\r' line endings inside a chunk.
                while (!line.IsEmpty)
                {
                    int nextCr = line.IndexOf('\r');
                    ReadOnlySpan<char> segment;
                    if (nextCr >= 0)
                    {
                        segment = line[..nextCr];
                        line = line[(nextCr + 1)..];
                    }
                    else
                    {
                        segment = line;
                        line = ReadOnlySpan<char>.Empty;
                    }

                    TryAddLine(segment, result);
                }

                continue;
            }

            TryAddLine(line, result);
        }

        return result;
    }

    private static void TryAddLine(ReadOnlySpan<char> line, List<DictionaryEntryItem> result)
    {
        ReadOnlySpan<char> trimmed = line.Trim();
        if (trimmed.IsEmpty || trimmed[0] == '#')
            return;

        int eq = trimmed.IndexOf('=');
        if (eq <= 0)
            return;

        ReadOnlySpan<char> source = trimmed[..eq].Trim();
        if (source.IsEmpty)
            return;

        ReadOnlySpan<char> target = trimmed[(eq + 1)..].Trim();
        result.Add(new DictionaryEntryItem(source.ToString(), target.ToString()));
    }
}
