using System.Net;
using System.Text.RegularExpressions;

namespace NovelForgeEngine.Desktop.Services.Import;

/// <summary>
/// Converts HTML/XHTML/RAWML markup into clean plain text with all tags, scripts, styles, and images removed.
/// </summary>
internal static partial class HtmlToPlainTextConverter
{
    /// <summary>
    /// Extracts the inner markup of the <c>&lt;body&gt;</c> element, or returns the original markup when absent.
    /// </summary>
    /// <param name="html">Raw HTML or XHTML document.</param>
    /// <returns>Body markup.</returns>
    public static string ExtractBody(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return string.Empty;

        var match = BodyRegex().Match(html);
        return match.Success ? match.Groups["inner"].Value : html;
    }

    /// <summary>
    /// Strips markup and returns normalized plain-text paragraphs.
    /// </summary>
    /// <param name="html">Raw HTML, XHTML, or MOBI RAWML markup.</param>
    /// <returns>Normalized plain text.</returns>
    public static string Convert(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return string.Empty;

        string text = CommentsRegex().Replace(html, string.Empty);
        text = NonContentBlockRegex().Replace(text, string.Empty);
        text = LineBreakRegex().Replace(text, "\n");
        text = BlockEndRegex().Replace(text, "\n\n");
        text = AnyTagRegex().Replace(text, string.Empty);
        text = WebUtility.HtmlDecode(text);

        return NormalizePlainText(text);
    }

    /// <summary>
    /// Normalizes line endings, trims lines, collapses horizontal whitespace, and limits consecutive blank lines.
    /// </summary>
    /// <param name="raw">Raw plain text.</param>
    /// <returns>Normalized plain text.</returns>
    public static string NormalizePlainText(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        string unified = raw.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        string[] lines = unified.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = HorizontalWhitespaceRegex().Replace(lines[i].Trim(), " ");
            lines[i] = line;
        }

        string joined = string.Join('\n', lines);
        return ExcessNewlineRegex().Replace(joined, "\n\n").Trim();
    }

    /// <summary>
    /// Extracts the plain text of the first <c>&lt;h1&gt;</c>, <c>&lt;h2&gt;</c>, or <c>&lt;h3&gt;</c> element, if present.
    /// </summary>
    /// <param name="html">HTML markup snippet.</param>
    /// <returns>The trimmed heading text, or <see langword="null"/> when none is found.</returns>
    public static string? ExtractFirstHeading(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return null;

        var match = HeadingRegex().Match(html);
        if (!match.Success)
            return null;

        string text = Convert(match.Groups["inner"].Value);
        if (string.IsNullOrWhiteSpace(text))
            return null;

        return text.Replace('\n', ' ').Trim();
    }

    /// <summary>
    /// Extracts the plain text of the <c>&lt;title&gt;</c> element inside HTML markup, if present.
    /// </summary>
    /// <param name="html">HTML markup document.</param>
    /// <returns>The trimmed title text, or <see langword="null"/> when none is found.</returns>
    public static string? ExtractHtmlTitle(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return null;

        var match = TitleRegex().Match(html);
        if (!match.Success)
            return null;

        string text = Convert(match.Groups["inner"].Value);
        if (string.IsNullOrWhiteSpace(text))
            return null;

        return text.Replace('\n', ' ').Trim();
    }

    /// <summary>
    /// Removes a leading duplicate title line from extracted chapter text when it matches <paramref name="title"/>.
    /// </summary>
    /// <param name="plainText">Extracted plain-text chapter body.</param>
    /// <param name="title">Resolved chapter title.</param>
    /// <returns>Body text without the duplicate leading heading line.</returns>
    public static string StripLeadingTitleLine(string plainText, string? title)
    {
        if (string.IsNullOrWhiteSpace(plainText) || string.IsNullOrWhiteSpace(title))
            return plainText;

        string normalizedTitle = title.Trim();
        int newlineIndex = plainText.IndexOf('\n', StringComparison.Ordinal);
        string firstLine = newlineIndex >= 0 ? plainText[..newlineIndex].Trim() : plainText.Trim();

        if (!string.Equals(firstLine, normalizedTitle, StringComparison.OrdinalIgnoreCase))
            return plainText;

        return newlineIndex >= 0 ? plainText[(newlineIndex + 1)..].Trim() : string.Empty;
    }

    [GeneratedRegex(
        @"<body\b[^>]*>(?<inner>.*?)</body>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex BodyRegex();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex CommentsRegex();

    [GeneratedRegex(
        @"<(script|style|head|iframe|noscript|svg|canvas|audio|video|template)\b[^>]*>.*?</\1\s*>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex NonContentBlockRegex();

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreakRegex();

    [GeneratedRegex(
        @"</(?:p|div|li|h[1-6]|blockquote|section|article|tr)\s*>|<hr\s*/?>|<mbp:pagebreak\s*/?>",
        RegexOptions.IgnoreCase)]
    private static partial Regex BlockEndRegex();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex AnyTagRegex();

    [GeneratedRegex(@"[ \t\u00A0]+")]
    private static partial Regex HorizontalWhitespaceRegex();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex ExcessNewlineRegex();

    [GeneratedRegex(
        @"<(?<tag>h[1-3])\b[^>]*>(?<inner>.*?)</\k<tag>>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(
        @"<title\b[^>]*>(?<inner>.*?)</title>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TitleRegex();
}
