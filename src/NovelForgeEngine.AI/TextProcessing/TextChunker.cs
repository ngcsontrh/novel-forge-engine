using System.Buffers;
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
/// Pre-compiled glossary lookup structure using <see cref="SearchValues{T}"/> and
/// first-character buckets ordered longest-match-first.
/// </summary>
internal sealed class CompiledGlossary
{
    /// <summary>Gets all enabled glossary entries ordered descending by source length.</summary>
    public GlossaryEntry[] Entries { get; }

    /// <summary>Gets the vectorized multi-string matcher for fast scanning.</summary>
    public SearchValues<string> SearchValues { get; }

    /// <summary>Gets entries bucketed by uppercased first character in longest-match-first order.</summary>
    public Dictionary<char, GlossaryEntry[]> BucketsByFirstChar { get; }

    internal CompiledGlossary(
        GlossaryEntry[] entries,
        SearchValues<string> searchValues,
        Dictionary<char, GlossaryEntry[]> bucketsByFirstChar)
    {
        Entries = entries;
        SearchValues = searchValues;
        BucketsByFirstChar = bucketsByFirstChar;
    }
}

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
        int pendingCharCount = 0;

        void Flush()
        {
            if (pending.Count > 0)
            {
                batches.Add([.. pending]);
                pending.Clear();
                pendingCharCount = 0;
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
                if (pending.Count >= MaxChunkLines || pendingCharCount + 1 + line.Length > MaxChunkChars)
                {
                    Flush();
                }
                else
                {
                    var candidate = string.Join("\n", pending.Select(static c => c.Text).Append(line));
                    if (tokenizer.CountTokens(candidate) > MaxChunkTokens)
                        Flush();
                }
            }

            pendingCharCount = pending.Count == 0 ? line.Length : pendingCharCount + 1 + line.Length;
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
    /// Compiles enabled glossary entries into a reusable matcher structure, returning <c>null</c>
    /// if no valid enabled entries are present.
    /// </summary>
    public static CompiledGlossary? PrepareGlossary(IReadOnlyList<GlossaryEntry>? glossary)
    {
        if (glossary is null || glossary.Count == 0)
            return null;

        var entries = glossary
            .Where(static g => g.Enabled && !string.IsNullOrEmpty(g.Source) && !string.IsNullOrEmpty(g.Target))
            .OrderByDescending(static g => g.Source.Length)
            .ToArray();

        if (entries.Length == 0)
            return null;

        var sources = new string[entries.Length];
        var bucketLists = new Dictionary<char, List<GlossaryEntry>>();

        for (int i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];
            sources[i] = entry.Source;
            char key = char.ToUpperInvariant(entry.Source[0]);
            if (!bucketLists.TryGetValue(key, out var list))
            {
                list = [];
                bucketLists[key] = list;
            }
            list.Add(entry);
        }

        var buckets = new Dictionary<char, GlossaryEntry[]>(bucketLists.Count);
        foreach (var (key, list) in bucketLists)
            buckets[key] = [.. list];

        var searchValues = SearchValues.Create(sources, StringComparison.OrdinalIgnoreCase);
        return new CompiledGlossary(entries, searchValues, buckets);
    }

    /// <summary>
    /// Splits a text segment around enabled glossary entries (longest match first) so matched terms
    /// are replaced directly while remaining segments are sent to the neural translator.
    /// </summary>
    public static List<(string Text, string? Replacement)> SplitByGlossary(
        string text,
        IReadOnlyList<GlossaryEntry>? glossary) =>
        SplitByGlossary(text, PrepareGlossary(glossary));

    /// <summary>
    /// Splits a text segment using a pre-compiled glossary matcher (longest match first).
    /// </summary>
    public static List<(string Text, string? Replacement)> SplitByGlossary(
        string text,
        CompiledGlossary? compiled)
    {
        if (compiled is null || text.Length == 0)
            return [(text, null)];

        List<(string, string?)>? parts = null;
        StringBuilder? fallbackBuffer = null;
        int position = 0;
        int untranslatedStart = 0;

        while (position < text.Length)
        {
            int relIdx = text.AsSpan(position).IndexOfAny(compiled.SearchValues);
            if (relIdx < 0)
            {
                if (parts is null && fallbackBuffer is null)
                    return [(text, null)];

                parts ??= [];
                if (fallbackBuffer is not null)
                {
                    fallbackBuffer.Append(text, position, text.Length - position);
                    parts.Add((fallbackBuffer.ToString(), null));
                }
                else
                {
                    parts.Add((text[untranslatedStart..], null));
                }
                break;
            }

            int matchPos = position + relIdx;
            GlossaryEntry? match = null;
            char firstKey = char.ToUpperInvariant(text[matchPos]);
            if (compiled.BucketsByFirstChar.TryGetValue(firstKey, out var bucket))
            {
                foreach (var entry in bucket)
                {
                    if (matchPos + entry.Source.Length <= text.Length &&
                        text.AsSpan(matchPos, entry.Source.Length).Equals(entry.Source.AsSpan(), StringComparison.OrdinalIgnoreCase))
                    {
                        match = entry;
                        break;
                    }
                }
            }

            if (match is null)
            {
                // Fallback for any exotic Unicode case folding under InvariantGlobalization.
                foreach (var entry in compiled.Entries)
                {
                    if (matchPos + entry.Source.Length <= text.Length &&
                        text.AsSpan(matchPos, entry.Source.Length).Equals(entry.Source.AsSpan(), StringComparison.OrdinalIgnoreCase))
                    {
                        match = entry;
                        break;
                    }
                }
            }

            if (match is null)
            {
                fallbackBuffer ??= new StringBuilder();
                if (matchPos > untranslatedStart)
                    fallbackBuffer.Append(text, untranslatedStart, matchPos - untranslatedStart);
                fallbackBuffer.Append(text[matchPos]);
                position = matchPos + 1;
                untranslatedStart = position;
                continue;
            }

            parts ??= [];
            if (fallbackBuffer is not null)
            {
                if (matchPos > untranslatedStart)
                    fallbackBuffer.Append(text, untranslatedStart, matchPos - untranslatedStart);
                if (fallbackBuffer.Length > 0)
                {
                    parts.Add((fallbackBuffer.ToString(), null));
                    fallbackBuffer.Clear();
                }
            }
            else if (matchPos > untranslatedStart)
            {
                parts.Add((text[untranslatedStart..matchPos], null));
            }

            parts.Add((match.Source, match.Target));
            position = matchPos + match.Source.Length;
            untranslatedStart = position;
        }

        if (fallbackBuffer is { Length: > 0 })
        {
            parts ??= [];
            parts.Add((fallbackBuffer.ToString(), null));
        }

        if (parts is null)
            return [(text, null)];

        return parts;
    }

    /// <summary>
    /// Checks whether <paramref name="text"/> contains only whitespace and punctuation/symbols (no letters or digits),
    /// and if so maps common fullwidth CJK punctuation to standard Vietnamese/Latin punctuation so the segment
    /// does not need to be sent to the neural translator.
    /// </summary>
    public static bool TryTranslatePunctuationOnly(string text, out string mapped)
    {
        if (string.IsNullOrEmpty(text))
        {
            mapped = string.Empty;
            return true;
        }

        foreach (char c in text)
        {
            if (char.IsLetterOrDigit(c))
            {
                mapped = string.Empty;
                return false;
            }
        }

        var sb = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            sb.Append(c switch
            {
                '。' => '.',
                '，' => ',',
                '、' => ',',
                '；' => ';',
                '：' => ':',
                '！' => '!',
                '？' => '?',
                '（' => '(',
                '）' => ')',
                '【' => '[',
                '】' => ']',
                '\u3000' => ' ',
                _ => c,
            });
        }

        mapped = sb.ToString();
        return true;
    }

    /// <summary>
    /// Joins translated segments and glossary replacements with natural spacing around word and punctuation boundaries,
    /// including non-ASCII Vietnamese accented characters.
    /// </summary>
    public static string JoinTranslatedParts(IReadOnlyList<(string Value, bool IsGlossary)> parts)
    {
        var sb = new StringBuilder();
        bool previousWasGlossary = false;
        foreach (var (value, isGlossary) in parts)
        {
            if (value.Length == 0)
            {
                previousWasGlossary = isGlossary;
                continue;
            }

            if ((previousWasGlossary || isGlossary) &&
                sb.Length > 0 &&
                NeedsSpaceBetween(sb[^1], value[0]))
            {
                sb.Append(' ');
            }

            string partToAppend = previousWasGlossary && !isGlossary
                ? LowercaseContinuationIfNeeded(sb, value)
                : value;

            sb.Append(partToAppend);
            previousWasGlossary = isGlossary;
        }
        return sb.ToString();
    }

    private static string LowercaseContinuationIfNeeded(StringBuilder previousText, string segment)
    {
        if (segment.Length == 0 || !char.IsUpper(segment[0]))
            return segment;

        // Keep casing if the previous text ends at a sentence or dialogue boundary.
        char lastNonSpace = GetLastNonWhitespaceChar(previousText);
        if (lastNonSpace is '\0' or '.' or '!' or '?' or ':' or ';' or '…' or '“' or '‘' or '«' or '\n' or '\r')
            return segment;

        // Keep acronyms (e.g., "AI", "HP").
        if (segment.Length > 1 && char.IsUpper(segment[1]))
            return segment;

        // Keep likely multi-word proper nouns (e.g., "Trung Quốc", "Bắc Kinh").
        if (SecondWordStartsWithUpper(segment))
            return segment;

        return string.Create(segment.Length, segment, static (span, src) =>
        {
            src.AsSpan().CopyTo(span);
            span[0] = char.ToLowerInvariant(src[0]);
        });
    }

    private static char GetLastNonWhitespaceChar(StringBuilder sb)
    {
        for (int i = sb.Length - 1; i >= 0; i--)
        {
            if (!char.IsWhiteSpace(sb[i]))
                return sb[i];
        }
        return '\0';
    }

    private static bool SecondWordStartsWithUpper(string segment)
    {
        int i = 0;
        while (i < segment.Length && char.IsLetterOrDigit(segment[i]))
            i++;

        while (i < segment.Length && segment[i] == ' ')
            i++;

        return i < segment.Length && char.IsUpper(segment[i]);
    }

    private static bool NeedsSpaceBetween(char prev, char next)
    {
        if (char.IsWhiteSpace(prev) || char.IsWhiteSpace(next))
            return false;

        bool prevWord = char.IsLetterOrDigit(prev);
        bool nextWord = char.IsLetterOrDigit(next);
        if (prevWord && nextWord)
            return true;

        if (nextWord && prev is ',' or '.' or '!' or '?' or ';' or ':' or '”' or '’' or ')' or ']' or '»')
            return true;

        if (prevWord && next is '“' or '‘' or '(' or '[' or '«')
            return true;

        return false;
    }
}
