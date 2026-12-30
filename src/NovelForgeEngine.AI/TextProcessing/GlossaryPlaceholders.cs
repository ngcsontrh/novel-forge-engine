using System.Text;
using System.Text.RegularExpressions;

namespace NovelForgeEngine.AI;

/// <summary>
/// Tracks a single assigned placeholder token, its target replacement text, and its expected occurrence count.
/// </summary>
/// <param name="Token">Placeholder string injected into the source chunk (e.g. <c>P0X</c>).</param>
/// <param name="Target">Target-language glossary replacement restored after decoding.</param>
/// <param name="ExpectedCount">Number of times <paramref name="Token"/> appears in the prepared source chunk.</param>
internal sealed record PlaceholderEntry(string Token, string Target, int ExpectedCount);

/// <summary>
/// Represents a source chunk rewritten with compact per-chunk glossary placeholders ready for neural translation.
/// </summary>
/// <param name="Text">Source text with matched glossary terms replaced by placeholder tokens.</param>
/// <param name="Entries">Ordered table of placeholder mappings assigned for this chunk.</param>
internal sealed record PlaceholderPlan(string Text, IReadOnlyList<PlaceholderEntry> Entries);

/// <summary>
/// Rewrites matched glossary terms into compact single-digit placeholder tokens (<c>P0X</c>–<c>P7X</c>)
/// so the neural translator sees full sentence context, then strictly validates and restores them.
/// </summary>
internal static partial class GlossaryPlaceholders
{
    /// <summary>
    /// Maximum number of distinct glossary terms replaced with placeholders in a single chunk.
    /// Empirically set to <c>8</c> (<c>P0X</c>–<c>P7X</c>) for zero verification failures and fastest throughput
    /// on <c>HachimiMT-60-QT-ONNX</c>.
    /// </summary>
    public const int MaxDistinctTerms = 8;

    [GeneratedRegex(@"P(\d+)X")]
    private static partial Regex PlaceholderRegex();

    [GeneratedRegex(@"[。！？!?；;，、,]")]
    private static partial Regex SplitPunctuationRegex();

    [GeneratedRegex(@"[。！？!?；;…\u201d\u2019』」）〉》""')\]]")]
    private static partial Regex ClosingPunctuationRegex();

    /// <summary>
    /// Splits <paramref name="text"/> at sentence or clause punctuation when it contains more than
    /// <see cref="MaxDistinctTerms"/> distinct glossary matches so each sub-chunk can use
    /// <c>P0X</c>–<c>P7X</c> placeholders. Indivisible clauses that still exceed the limit are
    /// returned as-is so the caller falls back to <see cref="TextChunker.SplitByGlossary(string, CompiledGlossary?)"/>.
    /// </summary>
    public static List<string> SplitToTermBudget(string text, CompiledGlossary compiled)
    {
        ArgumentNullException.ThrowIfNull(compiled);

        if (string.IsNullOrEmpty(text) || CountDistinctTerms(text, compiled) <= MaxDistinctTerms)
            return [text];

        int midpoint = text.Length / 2;
        int boundary = -1;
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

        if (boundary <= 0 || boundary >= text.Length)
            return [text];

        string first = text[..boundary].Trim();
        string second = text[boundary..].Trim();
        if (first.Length == 0 || second.Length == 0)
            return [text];

        var result = SplitToTermBudget(first, compiled);
        result.AddRange(SplitToTermBudget(second, compiled));
        return result;
    }

    private static int CountDistinctTerms(string text, CompiledGlossary compiled)
    {
        var parts = TextChunker.SplitByGlossary(text, compiled);
        if (parts.Count == 1 && parts[0].Replacement is null)
            return 0;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (partText, replacement) in parts)
        {
            if (replacement is not null)
                seen.Add(partText);
        }

        return seen.Count;
    }

    /// <summary>
    /// Attempts to rewrite <paramref name="text"/> using <paramref name="compiled"/> into per-chunk
    /// <c>P0X</c>–<c>P7X</c> placeholders.
    /// </summary>
    /// <returns>
    /// <c>true</c> if safe to send through the placeholder path (<paramref name="plan"/> is <c>null</c>
    /// when no glossary terms matched); <c>false</c> when the chunk collides with an existing placeholder
    /// pattern or exceeds <see cref="MaxDistinctTerms"/> and should fall back to <see cref="TextChunker.SplitByGlossary(string, CompiledGlossary?)"/>.
    /// </returns>
    public static bool TryPrepare(string text, CompiledGlossary compiled, out PlaceholderPlan? plan)
    {
        ArgumentNullException.ThrowIfNull(compiled);

        if (string.IsNullOrEmpty(text))
        {
            plan = null;
            return true;
        }

        if (PlaceholderRegex().IsMatch(text))
        {
            plan = null;
            return false;
        }

        var parts = TextChunker.SplitByGlossary(text, compiled);
        if (parts.Count == 1 && parts[0].Replacement is null)
        {
            plan = null;
            return true;
        }

        var sb = new StringBuilder(text.Length);
        var assignedBySource = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<PlaceholderEntry>(MaxDistinctTerms);

        foreach (var (partText, replacement) in parts)
        {
            if (replacement is null)
            {
                sb.Append(partText);
                continue;
            }

            if (!assignedBySource.TryGetValue(partText, out int id))
            {
                if (entries.Count >= MaxDistinctTerms)
                {
                    plan = null;
                    return false;
                }

                id = entries.Count;
                assignedBySource[partText] = id;
                entries.Add(new PlaceholderEntry($"P{id}X", replacement, ExpectedCount: 0));
            }

            var current = entries[id];
            entries[id] = current with { ExpectedCount = current.ExpectedCount + 1 };
            sb.Append(current.Token);
        }

        plan = entries.Count == 0 ? null : new PlaceholderPlan(sb.ToString(), entries);
        return true;
    }

    /// <summary>
    /// Strictly validates that every assigned placeholder appears the exact expected number of times
    /// with no stray or corrupted placeholder tokens, then restores target glossary strings with
    /// natural word/punctuation spacing.
    /// </summary>
    public static bool TryRestore(string translatedText, PlaceholderPlan plan, out string restored)
    {
        ArgumentNullException.ThrowIfNull(plan);

        if (string.IsNullOrEmpty(translatedText))
        {
            restored = string.Empty;
            return false;
        }

        var matches = PlaceholderRegex().Matches(translatedText);
        if (matches.Count == 0)
        {
            restored = string.Empty;
            return false;
        }

        var actualCounts = new int[plan.Entries.Count];
        var segments = new List<(string Value, bool IsGlossary)>(matches.Count * 2 + 1);
        int cursor = 0;

        foreach (Match match in matches)
        {
            if (!int.TryParse(match.Groups[1].ValueSpan, out int id) ||
                id < 0 ||
                id >= plan.Entries.Count)
            {
                restored = string.Empty;
                return false;
            }

            actualCounts[id]++;

            if (match.Index > cursor)
                segments.Add((translatedText[cursor..match.Index], false));

            segments.Add((plan.Entries[id].Target, true));
            cursor = match.Index + match.Length;
        }

        for (int i = 0; i < plan.Entries.Count; i++)
        {
            if (actualCounts[i] != plan.Entries[i].ExpectedCount)
            {
                restored = string.Empty;
                return false;
            }
        }

        if (cursor < translatedText.Length)
            segments.Add((translatedText[cursor..], false));

        restored = TextChunker.JoinTranslatedParts(segments);
        return true;
    }
}
