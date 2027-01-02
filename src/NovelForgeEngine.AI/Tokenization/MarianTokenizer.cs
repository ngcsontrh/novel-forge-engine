using System.Text;
using System.Text.Json;
using Microsoft.ML.Tokenizers;

namespace NovelForgeEngine.AI;

/// <summary>
/// NativeAOT-compatible SentencePiece tokenizer for MarianMT models, with ICU-free fullwidth
/// punctuation normalization and vocabulary ID mapping.
/// </summary>
internal sealed class MarianTokenizer
{
    private readonly SentencePieceTokenizer _sourceSp;
    private readonly SentencePieceTokenizer _targetSp;
    private readonly Dictionary<string, int> _vocab;
    private readonly string?[]? _inverseVocab;
    private readonly HashSet<int> _specialTokenIds;

    /// <summary>Gets the padding token ID.</summary>
    public int PadTokenId { get; }

    /// <summary>Gets the beginning-of-sequence token ID.</summary>
    public int BosTokenId { get; }

    /// <summary>Gets the end-of-sequence token ID.</summary>
    public int EosTokenId { get; }

    /// <summary>Gets the unknown token ID.</summary>
    public int UnkTokenId { get; }

    /// <summary>Gets the initial decoder start token ID.</summary>
    public int DecoderStartTokenId { get; }

    /// <summary>Gets the forced end-of-sequence token ID applied at the final decoding step, if configured.</summary>
    public int? ForcedEosTokenId { get; }

    /// <summary>Gets the model vocabulary size.</summary>
    public int VocabSize { get; }

    /// <summary>
    /// Loads SentencePiece models, vocabulary, and special token configuration from <paramref name="modelDirectory"/>.
    /// </summary>
    /// <param name="modelDirectory">Directory containing <c>config.json</c>, <c>vocab.json</c>, <c>source.spm</c>, and <c>target.spm</c>.</param>
    /// <param name="useVocabInverseForDecode">
    /// When <c>true</c>, decodes generated IDs through the inverse <c>vocab.json</c> piece mapping with SentencePiece
    /// <c>▁</c> and <c>&lt;0xXX&gt;</c> byte-fallback reconstruction instead of passing raw IDs directly to <c>target.spm</c>.
    /// Required for compact-vocabulary models such as Hachimi2-30-QT where model IDs differ from raw <c>.spm</c> IDs.
    /// </param>
    public MarianTokenizer(string modelDirectory, bool useVocabInverseForDecode = false)
    {
        var configPath = Path.Combine(modelDirectory, "config.json");
        var genConfigPath = Path.Combine(modelDirectory, "generation_config.json");
        var vocabPath = Path.Combine(modelDirectory, "vocab.json");
        var sourceSpmPath = Path.Combine(modelDirectory, "source.spm");
        var targetSpmPath = Path.Combine(modelDirectory, "target.spm");

        using var configDoc = JsonDocument.Parse(File.ReadAllText(configPath));
        var root = configDoc.RootElement;
        PadTokenId = root.GetProperty("pad_token_id").GetInt32();
        BosTokenId = root.GetProperty("bos_token_id").GetInt32();
        EosTokenId = root.GetProperty("eos_token_id").GetInt32();
        DecoderStartTokenId = root.GetProperty("decoder_start_token_id").GetInt32();
        VocabSize = root.GetProperty("vocab_size").GetInt32();

        if (File.Exists(genConfigPath))
        {
            using var genDoc = JsonDocument.Parse(File.ReadAllText(genConfigPath));
            if (genDoc.RootElement.TryGetProperty("forced_eos_token_id", out var forcedEos) &&
                forcedEos.ValueKind == JsonValueKind.Number)
            {
                ForcedEosTokenId = forcedEos.GetInt32();
            }
        }

        _vocab = new Dictionary<string, int>(VocabSize, StringComparer.Ordinal);
        _inverseVocab = useVocabInverseForDecode ? new string?[VocabSize] : null;
        using (var vocabDoc = JsonDocument.Parse(File.ReadAllText(vocabPath)))
        {
            foreach (var prop in vocabDoc.RootElement.EnumerateObject())
            {
                int id = prop.Value.GetInt32();
                _vocab[prop.Name] = id;
                if (_inverseVocab is not null && (uint)id < (uint)_inverseVocab.Length)
                    _inverseVocab[id] = prop.Name;
            }
        }
        UnkTokenId = _vocab.TryGetValue("<unk>", out var unk) ? unk : 3;

        _specialTokenIds = [PadTokenId, BosTokenId, EosTokenId, UnkTokenId];

        using (var srcStream = File.OpenRead(sourceSpmPath))
        {
            _sourceSp = SentencePieceTokenizer.Create(
                srcStream,
                addBeginningOfSentence: false,
                addEndOfSentence: false);
        }

        using (var tgtStream = File.OpenRead(targetSpmPath))
        {
            _targetSp = SentencePieceTokenizer.Create(
                tgtStream,
                addBeginningOfSentence: false,
                addEndOfSentence: false);
        }
    }

    /// <summary>
    /// Normalizes and encodes source text into vocabulary token IDs.
    /// </summary>
    public int[] Encode(string text, bool addSpecialTokens = true)
    {
        // Explicit fullwidth->halfwidth normalization (works even when InvariantGlobalization=true in NativeAOT)
        var normalized = NormalizeForSentencePiece(text);
        var tokens = _sourceSp.EncodeToTokens(normalized, out _);
        var count = tokens.Count + (addSpecialTokens ? 1 : 0);
        var ids = new int[count];
        for (int i = 0; i < tokens.Count; i++)
        {
            ids[i] = _vocab.TryGetValue(tokens[i].Value, out var id) ? id : UnkTokenId;
        }
        if (addSpecialTokens)
        {
            ids[tokens.Count] = EosTokenId;
        }
        return ids;
    }

    private static string NormalizeForSentencePiece(string text)
    {
        bool needsNormalization = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c is (>= '\uFF01' and <= '\uFF5E') or '\u3000')
            {
                needsNormalization = true;
                break;
            }
        }

        if (!needsNormalization)
            return text;

        return string.Create(text.Length, text, static (span, src) =>
        {
            for (int i = 0; i < src.Length; i++)
            {
                char c = src[i];
                if (c is >= '\uFF01' and <= '\uFF5E')
                {
                    // Fullwidth ASCII variants (！＂＃...，．...：；...？...～) -> ASCII (!"#...,.:;...?...~)
                    span[i] = (char)(c - 0xFEE0);
                }
                else if (c == '\u3000')
                {
                    // Ideographic space -> ASCII space
                    span[i] = ' ';
                }
                else
                {
                    span[i] = c;
                }
            }
        });
    }

    /// <summary>
    /// Returns the encoded token count (including special tokens) for chunk-budget checks.
    /// </summary>
    public int CountTokens(string text) =>
        _sourceSp.CountTokens(
            NormalizeForSentencePiece(text),
            addBeginningOfSentence: false,
            addEndOfSentence: false) + 1;

    /// <summary>
    /// Decodes generated token IDs back into target text using the target SentencePiece model
    /// or inverse <c>vocab.json</c> piece decoding when enabled.
    /// </summary>
    public string Decode(ReadOnlySpan<int> tokenIds, bool skipSpecialTokens = true)
    {
        if (_inverseVocab is not null)
            return DecodePieces(tokenIds, _inverseVocab, _specialTokenIds, skipSpecialTokens);

        var filtered = new List<int>(tokenIds.Length);
        foreach (var id in tokenIds)
        {
            if (skipSpecialTokens && _specialTokenIds.Contains(id))
                continue;
            filtered.Add(id);
        }
        return filtered.Count == 0 ? string.Empty : _targetSp.Decode(filtered);
    }

    /// <summary>
    /// Decodes SentencePiece pieces mapped from compact model IDs, handling <c>▁</c> word-boundary
    /// markers and <c>&lt;0xXX&gt;</c> UTF-8 byte-fallback tokens.
    /// </summary>
    internal static string DecodePieces(
        ReadOnlySpan<int> tokenIds,
        ReadOnlySpan<string?> inverseVocab,
        IReadOnlySet<int> specialTokenIds,
        bool skipSpecialTokens = true)
    {
        var sb = new StringBuilder(tokenIds.Length * 4);
        var byteBuffer = new List<byte>();

        void FlushBytes()
        {
            if (byteBuffer.Count == 0)
                return;

            sb.Append(Encoding.UTF8.GetString(byteBuffer.ToArray()));
            byteBuffer.Clear();
        }

        foreach (int id in tokenIds)
        {
            if (skipSpecialTokens && specialTokenIds.Contains(id))
                continue;

            if ((uint)id >= (uint)inverseVocab.Length)
                continue;

            string? piece = inverseVocab[id];
            if (string.IsNullOrEmpty(piece))
                continue;

            if (TryParseByteToken(piece, out byte value))
            {
                byteBuffer.Add(value);
                continue;
            }

            FlushBytes();
            sb.Append(piece);
        }

        FlushBytes();

        if (sb.Length == 0)
            return string.Empty;

        sb.Replace('\u2581', ' ');
        return sb.ToString().TrimStart(' ');
    }

    private static bool TryParseByteToken(string piece, out byte value)
    {
        value = 0;
        if (piece.Length != 6 ||
            piece[0] != '<' ||
            piece[1] != '0' ||
            piece[2] != 'x' ||
            piece[5] != '>')
        {
            return false;
        }

        return byte.TryParse(
            piece.AsSpan(3, 2),
            System.Globalization.NumberStyles.HexNumber,
            System.Globalization.CultureInfo.InvariantCulture,
            out value);
    }
}
