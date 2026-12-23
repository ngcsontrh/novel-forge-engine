namespace NovelForgeEngine.AI;

/// <summary>
/// Parses <c>source=target</c> dictionary lines and matches entries in text using a character trie
/// with greedy longest-match-first scanning.
/// </summary>
internal sealed class DictionaryMatcher
{
    /// <summary>
    /// Empty matcher instance containing zero entries.
    /// </summary>
    public static DictionaryMatcher Empty { get; } = new(new TrieNode(), 0);

    private readonly TrieNode _root;

    private DictionaryMatcher(TrieNode root, int count)
    {
        _root = root;
        EntryCount = count;
    }

    /// <summary>
    /// Gets the total number of unique entries indexed by this matcher.
    /// </summary>
    public int EntryCount { get; }

    /// <summary>
    /// Parses <c>source=target</c> lines into a dictionary mapping, ignoring blank lines,
    /// comment lines (<c>#</c> or <c>//</c>), and malformed entries.
    /// Later duplicate keys overwrite earlier ones.
    /// </summary>
    /// <param name="lines">Lines to parse.</param>
    /// <param name="entries">Target dictionary populated with parsed entries.</param>
    /// <param name="normalizeKey">Optional key normalizer (e.g. Traditional-to-Simplified conversion).</param>
    public static void ParseLines(
        IEnumerable<string> lines,
        Dictionary<string, string> entries,
        Func<string, string>? normalizeKey = null)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(entries);

        foreach (string rawLine in lines)
        {
            ReadOnlySpan<char> line = rawLine.AsSpan().Trim();
            if (line.IsEmpty || line[0] == '#' || line.StartsWith("//", StringComparison.Ordinal))
                continue;

            int eqIndex = line.IndexOf('=');
            if (eqIndex <= 0 || eqIndex >= line.Length - 1)
                continue;

            ReadOnlySpan<char> sourceSpan = line[..eqIndex].Trim();
            ReadOnlySpan<char> targetSpan = line[(eqIndex + 1)..].Trim();
            if (sourceSpan.IsEmpty || targetSpan.IsEmpty)
                continue;

            string source = sourceSpan.ToString();
            if (normalizeKey is not null)
                source = normalizeKey(source);

            entries[source] = targetSpan.ToString();
        }
    }

    /// <summary>
    /// Builds a compiled <see cref="DictionaryMatcher"/> from a key-value dictionary.
    /// </summary>
    public static DictionaryMatcher Build(IReadOnlyDictionary<string, string> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count == 0)
            return Empty;

        var root = new TrieNode();
        foreach (var (source, target) in entries)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(target))
                continue;

            var node = root;
            foreach (char ch in source)
            {
                node.Children ??= new Dictionary<char, TrieNode>();
                if (!node.Children.TryGetValue(ch, out var next))
                {
                    next = new TrieNode();
                    node.Children[ch] = next;
                }

                node = next;
            }

            node.Entry = new GlossaryEntry(source, target, Enabled: true);
        }

        return new DictionaryMatcher(root, entries.Count);
    }

    /// <summary>
    /// Scans <paramref name="text"/> and returns deduplicated matching entries in order of first appearance.
    /// Prefers the longest matching key at each position to avoid emitting nested prefixes.
    /// </summary>
    public IReadOnlyList<GlossaryEntry> ExtractMatches(string text)
    {
        if (EntryCount == 0 || string.IsNullOrEmpty(text))
            return [];

        List<GlossaryEntry>? results = null;
        HashSet<string>? seen = null;

        ReadOnlySpan<char> span = text.AsSpan();
        int i = 0;
        while (i < span.Length)
        {
            TrieNode node = _root;
            GlossaryEntry? bestMatch = null;
            int bestLength = 0;

            for (int j = i; j < span.Length; j++)
            {
                if (node.Children is null || !node.Children.TryGetValue(span[j], out var next))
                    break;

                node = next;
                if (node.Entry is not null)
                {
                    bestMatch = node.Entry;
                    bestLength = j - i + 1;
                }
            }

            if (bestMatch is not null)
            {
                seen ??= new HashSet<string>(StringComparer.Ordinal);
                if (seen.Add(bestMatch.Source))
                {
                    results ??= [];
                    results.Add(bestMatch);
                }

                i += bestLength;
            }
            else
            {
                i++;
            }
        }

        return results is null ? [] : results;
    }

    private sealed class TrieNode
    {
        public Dictionary<char, TrieNode>? Children { get; set; }

        public GlossaryEntry? Entry { get; set; }
    }
}
