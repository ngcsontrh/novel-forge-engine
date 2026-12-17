using System.Text;
using System.Text.RegularExpressions;

namespace NovelForgeEngine.AI;

/// <summary>
/// Post-processes translated Vietnamese novel text:
/// - Converts straight/fullwidth/CJK corner quotes (" ＂ 「 『) into nested curly quotes (“... ‘...’ ...”).
/// - Removes spaces immediately after opening quotes/brackets and before closing quotes/punctuation.
/// - Balances missing opening/closing dialogue quotes (“” / ‘’) per line.
/// - Capitalizes the first letter of newly opened dialogue when appropriate.
/// </summary>
internal static partial class TranslationPostProcessor
{
    private const string OpenContextChars = " \t\r\u3000:：,，(（[【—–…‥・>”’」』";
    private const string CloseContextChars = " \t\r\u3000.,!?;:…—–)）]】。，！？；：、」』";
    private const string WhitespaceChars = " \t\r\u3000";

    [GeneratedRegex(@"[ \t]{2,}")]
    private static partial Regex MultiSpaceRegex();

    [GeneratedRegex(@"([“‘«「『【《(\[{（［｛])[ \t]+")]
    private static partial Regex SpaceAfterOpenPunctRegex();

    [GeneratedRegex(@"[ \t]+([”’»」』】》)\]}）］｝,.!?;:])")]
    private static partial Regex SpaceBeforeClosePunctRegex();

    [GeneratedRegex(@"([:,;!?])([“‘])")]
    private static partial Regex MissingSpaceBeforeOpenQuoteRegex();

    [GeneratedRegex(@"([”’])(\p{L})")]
    private static partial Regex MissingSpaceAfterCloseQuoteRegex();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex ExcessBlankLinesRegex();

    /// <summary>
    /// Cleans all lines of a translated document, optionally referencing the source text to recover dropped dialogue quotes,
    /// then normalizes paragraph line breaks and surrounding whitespace (matching <c>novel-forge</c>'s <c>formatChapterText</c>).
    /// </summary>
    public static string Clean(string translatedText, string? sourceText = null)
    {
        if (string.IsNullOrEmpty(translatedText))
            return translatedText;

        var lines = translatedText.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
        var sourceLines = sourceText?.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string? srcLine = sourceLines is not null && i < sourceLines.Length ? sourceLines[i] : null;
            lines[i] = CleanLine(lines[i], srcLine);
        }

        return FormatChapterText(string.Join("\n", lines));
    }

    /// <summary>
    /// Formats chapter text identically to <c>novel-forge</c>'s <c>formatChapterText</c>:
    /// normalizes CRLF/CR to LF, trims every line, collapses 3+ consecutive newlines to a single blank line
    /// (<c>\n\n</c>), and trims leading/trailing whitespace.
    /// </summary>
    public static string FormatChapterText(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        var lines = text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
            lines[i] = lines[i].Trim();

        return ExcessBlankLinesRegex().Replace(string.Join("\n", lines), "\n\n").Trim();
    }

    /// <summary>
    /// Normalizes nested quotes, balances missing quotes, trims stray quote/punctuation spaces,
    /// and capitalizes dialogue starts on a single line.
    /// </summary>
    public static string CleanLine(string line, string? sourceLine = null)
    {
        if (string.IsNullOrWhiteSpace(line))
            return string.Empty;

        string s = line.Trim();

        // 1. Convert straight/fullwidth/CJK quotes into properly nested curly quotes (“... ‘...’ ...”).
        s = NormalizeNestedQuotes(s);

        // 2. Balance missing opening/closing quotes on this line.
        s = BalancePairedQuotes(s, '“', '”');
        s = BalancePairedQuotes(s, '‘', '’');

        // 3. If source line was entirely wrapped in dialogue quotes, ensure translated line didn't drop both.
        if (!string.IsNullOrWhiteSpace(sourceLine))
        {
            var srcTrim = sourceLine.Trim();
            bool srcStartsDouble = srcTrim.StartsWith('“') || srcTrim.StartsWith('"') || srcTrim.StartsWith('「') || srcTrim.StartsWith('『');
            bool srcEndsDouble = srcTrim.EndsWith('”') || srcTrim.EndsWith('"') || srcTrim.EndsWith('」') || srcTrim.EndsWith('』');
            if (srcStartsDouble && srcEndsDouble && !s.Contains('“'))
            {
                s = $"“{s}”";
            }
        }

        // 4. Remove spaces right after opening quotes/brackets and right before closing quotes/punctuation.
        s = SpaceAfterOpenPunctRegex().Replace(s, "$1");
        s = SpaceBeforeClosePunctRegex().Replace(s, "$1");

        // 5. Ensure a space after colon/comma before an opening quote, and after a closing quote before a word.
        s = MissingSpaceBeforeOpenQuoteRegex().Replace(s, "$1 $2");
        s = MissingSpaceAfterCloseQuoteRegex().Replace(s, "$1 $2");

        // 6. Collapse repeated spaces.
        s = MultiSpaceRegex().Replace(s, " ");

        // 7. Capitalize first letter inside an opening dialogue quote at start of line or after ':' / '.' / '!' / '?'.
        s = CapitalizeDialogueStarts(s);

        return s.Trim();
    }

    private static char ClassifyQuoteRole(char? prev, char? next)
    {
        bool canOpen = (prev is null || OpenContextChars.Contains(prev.Value))
            && next is not null
            && !WhitespaceChars.Contains(next.Value);
        bool canClose = (next is null || CloseContextChars.Contains(next.Value))
            && prev is not null
            && !WhitespaceChars.Contains(prev.Value);

        if (canOpen && !canClose) return 'O';
        if (canClose && !canOpen) return 'C';
        return 'U';
    }

    private static string NormalizeNestedQuotes(string s)
    {
        bool hasAnyQuote = false;
        foreach (char c in s)
        {
            if (c is '"' or '＂' or '\'' or '＇' or '“' or '”' or '‘' or '’' or '「' or '」' or '『' or '』')
            {
                hasAnyQuote = true;
                break;
            }
        }
        if (!hasAnyQuote)
            return s;

        int n = s.Length;

        // Pre-classify straight/fullwidth double quotes by surrounding context.
        var doubleRoles = new Dictionary<int, char>();
        for (int i = 0; i < n; i++)
        {
            if (s[i] is not ('"' or '＂'))
                continue;
            char? prev = i > 0 ? s[i - 1] : null;
            char? next = i + 1 < n ? s[i + 1] : null;
            doubleRoles[i] = ClassifyQuoteRole(prev, next);
        }

        // Pre-classify straight/fullwidth single quotes (ignoring apostrophes between letters/digits, e.g. don't).
        var singleIndices = new List<int>();
        var singleRoles = new List<char>();
        for (int i = 0; i < n; i++)
        {
            if (s[i] is not ('\'' or '＇'))
                continue;
            char? prev = i > 0 ? s[i - 1] : null;
            char? next = i + 1 < n ? s[i + 1] : null;
            if (prev is not null && next is not null && char.IsLetterOrDigit(prev.Value) && char.IsLetterOrDigit(next.Value))
                continue;
            singleIndices.Add(i);
            singleRoles.Add(ClassifyQuoteRole(prev, next));
        }

        var singleMap = new Dictionary<int, char>(singleIndices.Count);
        bool singleOpen = false;
        for (int i = 0; i < singleIndices.Count; i++)
        {
            char role = singleRoles[i];
            if (role == 'U')
                role = singleOpen ? 'C' : 'O';
            singleMap[singleIndices[i]] = role;
            singleOpen = role == 'O';
        }

        // Walk the line tracking quote nesting depth: depth 0 uses “...”, nested depth >= 1 uses ‘...’.
        int remainingExplicitCloses = 0;
        foreach (char c in s)
        {
            if (c is '”' or '」' or '』')
                remainingExplicitCloses++;
        }

        var sb = new StringBuilder(n + 2);
        int depth = 0;
        int straightDoubleDepth = 0;

        for (int i = 0; i < n; i++)
        {
            char c = s[i];
            if (c is '“' or '「' or '『')
            {
                sb.Append(depth == 0 ? '“' : '‘');
                depth++;
            }
            else if (c is '”' or '」' or '』')
            {
                remainingExplicitCloses = Math.Max(0, remainingExplicitCloses - 1);
                sb.Append(depth <= 1 ? '”' : '’');
                depth = Math.Max(0, depth - 1);
            }
            else if (c is '"' or '＂')
            {
                char role = doubleRoles[i];
                if (role == 'U')
                {
                    if (depth == 0)
                        role = 'O';
                    else if (straightDoubleDepth > 0)
                        role = 'C';
                    else
                        role = remainingExplicitCloses >= depth ? 'O' : 'C';
                }

                if (role == 'O')
                {
                    sb.Append(depth == 0 ? '“' : '‘');
                    depth++;
                    straightDoubleDepth++;
                }
                else
                {
                    sb.Append(depth <= 1 ? '”' : '’');
                    depth = Math.Max(0, depth - 1);
                    straightDoubleDepth = Math.Max(0, straightDoubleDepth - 1);
                }
            }
            else if (singleMap.TryGetValue(i, out char sRole))
            {
                sb.Append(sRole == 'O' ? '‘' : '’');
            }
            else
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    private static string BalancePairedQuotes(string s, char open, char close)
    {
        int openCount = 0;
        int closeCount = 0;
        foreach (char c in s)
        {
            if (c == open) openCount++;
            else if (c == close) closeCount++;
        }

        if (openCount == closeCount)
            return s;

        if (openCount > closeCount)
        {
            int missing = openCount - closeCount;
            return s.TrimEnd() + new string(close, missing);
        }

        int missingOpen = closeCount - openCount;
        var result = s;
        for (int m = 0; m < missingOpen; m++)
        {
            int firstClose = result.IndexOf(close);
            int colonBefore = firstClose > 0 ? result.LastIndexOf(':', firstClose) : -1;
            if (colonBefore >= 0 && colonBefore + 1 < firstClose)
            {
                int insertAt = colonBefore + 1;
                while (insertAt < result.Length && char.IsWhiteSpace(result[insertAt]))
                    insertAt++;
                result = result.Insert(insertAt, open.ToString());
            }
            else
            {
                result = open + result;
            }
        }
        return result;
    }

    private static string CapitalizeDialogueStarts(string s)
    {
        var chars = s.ToCharArray();
        for (int i = 0; i < chars.Length - 1; i++)
        {
            if (chars[i] is not ('“' or '‘'))
                continue;

            bool atStart = i == 0;
            bool afterPunct = false;
            if (!atStart)
            {
                int prev = i - 1;
                while (prev >= 0 && char.IsWhiteSpace(chars[prev]))
                    prev--;
                if (prev < 0 || chars[prev] is ':' or '.' or '!' or '?' or '—')
                    afterPunct = true;
            }

            if ((atStart || afterPunct) && char.IsLower(chars[i + 1]))
            {
                chars[i + 1] = char.ToUpperInvariant(chars[i + 1]);
            }
        }
        return new string(chars);
    }
}
