using System.Text;
using System.Text.RegularExpressions;

namespace NovelForgeEngine.AI;

/// <summary>
/// Represents a source text chunk and its originating line index in the document.
/// </summary>
internal sealed record SourceChunk(string Text, int LineIndex);

/// <summary>
/// Represents the chunked translation plan for a document along with its original line count.
/// </summary>
internal sealed record TranslationPlan(List<List<SourceChunk>> Batches, int LineCount);

/// <summary>
/// Splits source text into token- and character-bounded chunks while preserving chapter headings,
/// paragraph boundaries, and glossary term replacements.
/// </summary>
internal static partial class TextChunker
{
    /// <summary>Maximum encoded tokens allowed per chunk.</summary>
    public const int MaxChunkTokens = 160;

    /// <summary>Maximum UTF-16 characters allowed per chunk.</summary>
    public const int MaxChunkChars = 200;

    /// <summary>Maximum consecutive short lines grouped together in a chunk batch.</summary>
    public const int MaxChunkLines = 4;

    [GeneratedRegex(@"[。！？!?；;，、,]")]
    private static partial Regex SplitPunctuationRegex();

    [GeneratedRegex(@"[。！？!?；;…\u201d\u2019』」）〉》""')\]]")]
    private static partial Regex ClosingPunctuationRegex();

    [GeneratedRegex(@"^(?:书名|作者|简介|内容简介|作品简介)\s*[:：]")]
    private static partial Regex MetadataLineRegex();

    [GeneratedRegex(@"^第[0-9零〇一二三四五六七八九十百千万两]+[章节回卷部篇]")]
    private static partial Regex ChapterLineRegex();

    [GeneratedRegex(@"[。！？!?；;，,：:""“”]")]
    private static partial Regex HeadingDisqualifyingPunctRegex();

    private static bool FitsBudget(string text, MarianTokenizer tokenizer) =>
        text.Length <= MaxChunkChars && tokenizer.CountTokens(text) <= MaxChunkTokens;

    /// <summary>
    /// Builds a line-preserving translation chunk plan for the given source text.
    /// </summary>
    public static TranslationPlan BuildPlan(string text, MarianTokenizer tokenizer)
    {
        var lines = text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
        var batches = new List<List<SourceChunk>>();
        var pending = new List<SourceChunk>();

        void Flush()
        {
            if (pending.Count > 0)
            {
                batches.Add([.. pending]);
                pending.Clear();
            }
        }

        for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            var line = lines[lineIndex].Trim();
            if (line.Length == 0)
            {
                Flush();
                continue;
            }

            var pieces = SplitToBudget(line, tokenizer);
            bool isHeading = MetadataLineRegex().IsMatch(line) ||
                (line.Length <= 32 &&
                 ChapterLineRegex().IsMatch(line) &&
                 !HeadingDisqualifyingPunctRegex().IsMatch(line));

            if (pieces.Count > 1 || isHeading)
            {
                Flush();
                foreach (var piece in pieces)
                {
                    batches.Add([new SourceChunk(piece, lineIndex)]);
                }
                continue;
            }

            if (pending.Count > 0)
            {
                var candidate = string.Join("\n", pending.Select(c => c.Text).Append(line));
                if (pending.Count >= MaxChunkLines ||
                    candidate.Length > MaxChunkChars ||
                    tokenizer.CountTokens(candidate) > MaxChunkTokens)
                {
                    Flush();
                }
            }

            pending.Add(new SourceChunk(line, lineIndex));
        }

        Flush();
        return new TranslationPlan(batches, lines.Length);
    }

    private static List<string> SplitToBudget(string text, MarianTokenizer tokenizer)
    {
        if (FitsBudget(text, tokenizer))
            return [text];

        if (text.Length <= 1)
            throw new InvalidOperationException("A source character exceeds the translation chunk budget.");

        int midpoint = text.Length / 2;
        int boundary = midpoint;
        int nearestDistance = text.Length;

        for (int i = 0; i < text.Length - 1; i++)
        {
            if (!SplitPunctuationRegex().IsMatch(text.AsSpan(i, 1)))
                continue;

            int end = i + 1;
            while (end < text.Length && ClosingPunctuationRegex().IsMatch(text.AsSpan(end, 1)))
                end++;

            if (end < text.Length && Math.Abs(end - midpoint) < nearestDistance)
            {
                boundary = end;
                nearestDistance = Math.Abs(end - midpoint);
            }
        }

        string first = text[..boundary].Trim();
        string second = text[boundary..].Trim();
        if (first.Length == 0 || second.Length == 0)
        {
            boundary = midpoint;
            first = text[..boundary].Trim();
            second = text[boundary..].Trim();
        }

        var result = SplitToBudget(first, tokenizer);
        result.AddRange(SplitToBudget(second, tokenizer));
        return result;
    }

    /// <summary>
    /// Splits a text segment around enabled glossary entries (longest match first) so matched terms
    /// are replaced directly while remaining segments are sent to the neural translator.
    /// </summary>
    public static List<(string Text, string? Replacement)> SplitByGlossary(
        string text,
        IReadOnlyList<GlossaryEntry>? glossary)
    {
        if (glossary is null || glossary.Count == 0)
            return [(text, null)];

        var entries = glossary
            .Where(g => g.Enabled && !string.IsNullOrEmpty(g.Source) && !string.IsNullOrEmpty(g.Target))
            .OrderByDescending(g => g.Source.Length)
            .ToList();

        if (entries.Count == 0)
            return [(text, null)];

        var parts = new List<(string, string?)>();
        var untranslated = new StringBuilder();
        int position = 0;

        while (position < text.Length)
        {
            GlossaryEntry? match = null;
            foreach (var entry in entries)
            {
                if (position + entry.Source.Length <= text.Length &&
                    text.AsSpan(position, entry.Source.Length).Equals(entry.Source.AsSpan(), StringComparison.OrdinalIgnoreCase))
                {
                    match = entry;
                    break;
                }
            }

            if (match is null)
            {
                untranslated.Append(text[position]);
                position++;
                continue;
            }

            if (untranslated.Length > 0)
            {
                parts.Add((untranslated.ToString(), null));
                untranslated.Clear();
            }

            parts.Add((match.Source, match.Target));
            position += match.Source.Length;
        }

        if (untranslated.Length > 0)
            parts.Add((untranslated.ToString(), null));

        return parts;
    }

    /// <summary>
    /// Joins translated segments and glossary replacements with natural spacing around ASCII boundaries.
    /// </summary>
    public static string JoinTranslatedParts(IReadOnlyList<(string Value, bool IsGlossary)> parts)
    {
        var sb = new StringBuilder();
        bool previousWasGlossary = false;
        foreach (var (value, isGlossary) in parts)
        {
            if ((previousWasGlossary || isGlossary) &&
                value.Length > 0 &&
                sb.Length > 0 &&
                !char.IsWhiteSpace(sb[^1]) &&
                !char.IsWhiteSpace(value[0]) &&
                (char.IsAscii(sb[^1]) || char.IsAscii(value[0])))
            {
                sb.Append(' ');
            }
            sb.Append(value);
            previousWasGlossary = isGlossary;
        }
        return sb.ToString();
    }
}
