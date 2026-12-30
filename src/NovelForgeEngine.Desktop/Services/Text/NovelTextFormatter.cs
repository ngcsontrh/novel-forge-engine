using System.Text.RegularExpressions;

namespace NovelForgeEngine.Desktop.Services.Text;

/// <summary>
/// Normalizes novel prose formatting (quotes, whitespace, and paragraph breaks).
/// </summary>
internal static partial class NovelTextFormatter
{
    /// <summary>
    /// Trims lines, converts straight double quotes into smart quotes, fixes punctuation spacing,
    /// and collapses excessive blank lines.
    /// </summary>
    /// <param name="raw">Raw chapter text.</param>
    /// <returns>Normalized text.</returns>
    public static string Normalize(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;

        string unified = raw.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        string[] lines = unified.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string s = MultiSpaceRegex().Replace(lines[i].Trim(), " ");
            bool open = true;
            s = StraightQuoteRegex().Replace(s, _ =>
            {
                string quote = open ? "“" : "”";
                open = !open;
                return quote;
            });
            s = SpaceAfterOpenQuoteRegex().Replace(s, "$1");
            s = SpaceBeforeClosePunctRegex().Replace(s, "$1");
            s = SpaceAfterPunctBeforeOpenQuoteRegex().Replace(s, "$1 $2");
            lines[i] = s;
        }

        string joined = string.Join('\n', lines);
        return ExcessNewlineRegex().Replace(joined, "\n\n").Trim();
    }

    [GeneratedRegex(@"[ \t]{2,}")]
    private static partial Regex MultiSpaceRegex();

    [GeneratedRegex("\"")]
    private static partial Regex StraightQuoteRegex();

    [GeneratedRegex(@"([“‘«(\[{])[ \t]+")]
    private static partial Regex SpaceAfterOpenQuoteRegex();

    [GeneratedRegex(@"[ \t]+([”’»)\]}.,!?;:])")]
    private static partial Regex SpaceBeforeClosePunctRegex();

    [GeneratedRegex(@"([:,;!?])([“‘])")]
    private static partial Regex SpaceAfterPunctBeforeOpenQuoteRegex();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex ExcessNewlineRegex();
}
