using System.Buffers;
using System.Diagnostics;
using Microsoft.ML.OnnxRuntime;
using OpenccNetLib;

namespace NovelForgeEngine.AI;

/// <summary>
/// Executes MarianMT encoder-decoder translation models using ONNX Runtime with KV-cache
/// support for both greedy and beam search decoding.
/// </summary>
internal sealed class OnnxMarianTranslator : IDisposable
{
    private static readonly string[] EncoderInputNames = ["input_ids", "attention_mask"];
    private static readonly string[] DecoderInputNames = ["encoder_attention_mask", "input_ids", "encoder_hidden_states"];
    private static readonly Comparison<(int BeamOffset, int TokenId, float Score)> CandidateScoreDescending =
        static (a, b) => b.Score.CompareTo(a.Score);

    private readonly TranslationOptions _options;
    private readonly MarianTokenizer _tokenizer;
    private readonly Opencc? _opencc;
    private readonly Lock _openccLock = new();
    private readonly InferenceSession _encoderSession;
    private readonly InferenceSession _decoderSession;
    private readonly InferenceSession _decoderWithPastSession;
    private readonly RunOptions _runOptions = new();
    private readonly int _decoderLayers;
    private readonly string[] _decoderWithPastInputNames;

    /// <summary>
    /// Initializes a new translator instance and loads encoder/decoder ONNX sessions from disk.
    /// </summary>
    /// <param name="options">Model directory and decoding configuration options.</param>
    public OnnxMarianTranslator(TranslationOptions options)
    {
        _options = options;
        if (!Directory.Exists(options.ModelDirectory))
            throw new DirectoryNotFoundException($"Model directory not found: {options.ModelDirectory}");

        _tokenizer = new MarianTokenizer(options.ModelDirectory);
        _opencc = options.EnableT2S ? new Opencc() : null;

        _encoderSession = CreateSession(Path.Combine(options.ModelDirectory, "encoder_model.onnx"), options);
        _decoderSession = CreateSession(Path.Combine(options.ModelDirectory, "decoder_model.onnx"), options);
        _decoderWithPastSession = CreateSession(Path.Combine(options.ModelDirectory, "decoder_with_past_model.onnx"), options);

        _decoderLayers = _decoderWithPastSession.InputMetadata.Keys
            .Count(static k => k.EndsWith(".decoder.key", StringComparison.Ordinal));

        _decoderWithPastInputNames = new string[2 + _decoderLayers * 4];
        _decoderWithPastInputNames[0] = "encoder_attention_mask";
        _decoderWithPastInputNames[1] = "input_ids";
        for (int l = 0; l < _decoderLayers; l++)
        {
            int baseIdx = 2 + l * 4;
            _decoderWithPastInputNames[baseIdx] = $"past_key_values.{l}.decoder.key";
            _decoderWithPastInputNames[baseIdx + 1] = $"past_key_values.{l}.decoder.value";
            _decoderWithPastInputNames[baseIdx + 2] = $"past_key_values.{l}.encoder.key";
            _decoderWithPastInputNames[baseIdx + 3] = $"past_key_values.{l}.encoder.value";
        }
    }

    private static InferenceSession CreateSession(string modelPath, TranslationOptions options)
    {
        using var sessionOptions = new SessionOptions
        {
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR,
            InterOpNumThreads = 1,
        };

        if (options.IntraOpNumThreads > 0)
            sessionOptions.IntraOpNumThreads = options.IntraOpNumThreads;

        return new InferenceSession(modelPath, sessionOptions);
    }

    /// <summary>
    /// Computes a dynamic upper bound on generated tokens based on source length to prevent
    /// repetition loops on short chunks from stalling an entire batch.
    /// </summary>
    internal static int ComputeDynamicMaxNewTokens(int maxSrcLen, int configuredMaxNewTokens)
    {
        int dynamicCap = Math.Max(32, maxSrcLen * 3 + 32);
        return Math.Min(configuredMaxNewTokens, dynamicCap);
    }

    /// <summary>
    /// Returns indices ordered by encoded token length descending with stable index tie-breaking.
    /// </summary>
    internal static int[] OrderByLengthDescending(int[][] encoded)
    {
        var order = new int[encoded.Length];
        for (int i = 0; i < order.Length; i++)
            order[i] = i;

        Array.Sort(order, (a, b) =>
        {
            int cmp = encoded[b].Length.CompareTo(encoded[a].Length);
            return cmp != 0 ? cmp : a.CompareTo(b);
        });

        return order;
    }

    /// <summary>
    /// Expands kept batch positions into contiguous beam-row indices for compacting
    /// encoder attention masks and encoder KV-cache tensors during beam search shrinking.
    /// </summary>
    internal static void BuildCompactBeamIndices(
        ReadOnlySpan<int> keepActivePositions,
        int numBeams,
        Span<int> destination)
    {
        for (int np = 0; np < keepActivePositions.Length; np++)
        {
            int oldBase = keepActivePositions[np] * numBeams;
            int newBase = np * numBeams;
            for (int k = 0; k < numBeams; k++)
                destination[newBase + k] = oldBase + k;
        }
    }

    internal readonly record struct BeamNode(int Parent, int Token, int Length);

    internal static int[] ReconstructSequence(List<BeamNode> nodePool, int leafIndex, int? appendedToken = null)
    {
        if (leafIndex < 0)
            return appendedToken.HasValue ? [appendedToken.Value] : [];

        int baseLen = nodePool[leafIndex].Length;
        int totalLen = appendedToken.HasValue ? baseLen + 1 : baseLen;
        var result = new int[totalLen];

        if (appendedToken.HasValue)
            result[^1] = appendedToken.Value;

        int idx = leafIndex;
        for (int i = baseLen - 1; i >= 0; i--)
        {
            var node = nodePool[idx];
            result[i] = node.Token;
            idx = node.Parent;
        }

        return result;
    }

    private string ConvertT2S(string text)
    {
        if (_opencc is null)
            return text;

        lock (_openccLock)
        {
            return _opencc.T2S(text);
        }
    }

    /// <summary>
    /// Translates a single text payload with optional glossary replacement and decoding overrides.
    /// </summary>
    public TranslationResult Translate(
        string text,
        IReadOnlyList<GlossaryEntry>? glossary = null,
        TranslationRequestOptions? requestOptions = null)
    {
        var sw = Stopwatch.StartNew();

        string source = ConvertT2S(text);
        var plan = TextChunker.BuildPlan(source, _tokenizer);
        var chunks = plan.Batches.SelectMany(static b => b).ToList();

        var (translatedChunks, totalOutputTokens) = TranslateChunks(chunks, glossary, requestOptions);

        var lines = new List<string>[plan.LineCount];
        for (int i = 0; i < lines.Length; i++)
            lines[i] = [];

        for (int i = 0; i < chunks.Count; i++)
            lines[chunks[i].LineIndex].Add(translatedChunks[i].Trim());

        string rawOutput = string.Join("\n", lines.Select(static parts => string.Join(" ", parts)));
        string finalOutput = _options.EnablePostProcessing
            ? TranslationPostProcessor.Clean(rawOutput, source)
            : rawOutput;

        sw.Stop();
        return new TranslationResult(finalOutput, chunks.Count, totalOutputTokens, sw.Elapsed.TotalMilliseconds);
    }

    /// <summary>
    /// Batch-translates multiple chapters at once, pooling chunks across all chapters
    /// so every inference batch is fully saturated.
    /// </summary>
    public BatchTranslationResult TranslateChapters(
        IReadOnlyList<ChapterInput> chapters,
        IReadOnlyList<GlossaryEntry>? glossary = null,
        TranslationRequestOptions? requestOptions = null)
    {
        var sw = Stopwatch.StartNew();
        if (chapters.Count == 0)
            return new BatchTranslationResult([], 0, 0, 0);

        // Prepare plans for all chapters and pool all chunks into one flat list
        var chapterSources = new string[chapters.Count];
        var chapterPlans = new TranslationPlan[chapters.Count];
        var chapterChunkRanges = new (int Start, int Count)[chapters.Count];
        var titleChunkIndices = new int[chapters.Count];
        var pooledChunks = new List<SourceChunk>();

        for (int c = 0; c < chapters.Count; c++)
        {
            titleChunkIndices[c] = -1;
            if (!string.IsNullOrWhiteSpace(chapters[c].Title))
            {
                titleChunkIndices[c] = pooledChunks.Count;
                pooledChunks.Add(new SourceChunk(ConvertT2S(chapters[c].Title!), -1));
            }

            string source = ConvertT2S(chapters[c].Text);
            chapterSources[c] = source;
            var plan = TextChunker.BuildPlan(source, _tokenizer);
            chapterPlans[c] = plan;

            int start = pooledChunks.Count;
            foreach (var batch in plan.Batches)
                pooledChunks.AddRange(batch);

            chapterChunkRanges[c] = (start, pooledChunks.Count - start);
        }

        // Translate all pooled chunks together in full batches
        var (translatedAll, perChunkTokens, totalTokens) = TranslateChunksWithTokenCounts(
            pooledChunks,
            glossary,
            requestOptions);

        // Reassemble each chapter
        var chapterResults = new List<ChapterTranslationResult>(chapters.Count);
        int totalChunks = 0;

        for (int c = 0; c < chapters.Count; c++)
        {
            string? translatedTitle = null;
            int chapterTokens = 0;
            if (titleChunkIndices[c] >= 0)
            {
                int idx = titleChunkIndices[c];
                translatedTitle = _options.EnablePostProcessing
                    ? TranslationPostProcessor.CleanLine(translatedAll[idx], chapters[c].Title)
                    : translatedAll[idx].Trim();
                chapterTokens += perChunkTokens[idx];
            }

            var plan = chapterPlans[c];
            var (start, count) = chapterChunkRanges[c];
            totalChunks += count;

            var lines = new List<string>[plan.LineCount];
            for (int i = 0; i < lines.Length; i++)
                lines[i] = [];

            for (int i = 0; i < count; i++)
            {
                int poolIdx = start + i;
                lines[pooledChunks[poolIdx].LineIndex].Add(translatedAll[poolIdx].Trim());
                chapterTokens += perChunkTokens[poolIdx];
            }

            string rawOutput = string.Join("\n", lines.Select(static parts => string.Join(" ", parts)));
            string finalOutput = _options.EnablePostProcessing
                ? TranslationPostProcessor.Clean(rawOutput, chapterSources[c])
                : rawOutput;

            chapterResults.Add(new ChapterTranslationResult(
                chapters[c].Id,
                translatedTitle,
                finalOutput,
                count,
                chapterTokens));
        }

        sw.Stop();
        return new BatchTranslationResult(chapterResults, totalChunks, totalTokens, sw.Elapsed.TotalMilliseconds);
    }

    private (List<string> Outputs, int TotalTokens) TranslateChunks(
        List<SourceChunk> chunks,
        IReadOnlyList<GlossaryEntry>? glossary,
        TranslationRequestOptions? requestOptions)
    {
        var (outputs, _, totalTokens) = TranslateChunksWithTokenCounts(chunks, glossary, requestOptions);
        return (outputs, totalTokens);
    }

    private IReadOnlyList<GlossaryEntry>? NormalizeGlossary(IReadOnlyList<GlossaryEntry>? glossary)
    {
        if (glossary is null || glossary.Count == 0 || _opencc is null)
            return glossary;

        var normalized = new List<GlossaryEntry>(glossary.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in glossary)
        {
            if (string.IsNullOrEmpty(entry.Source))
                continue;

            string source = ConvertT2S(entry.Source);
            if (seen.Add(source))
                normalized.Add(entry with { Source = source });
        }

        return normalized;
    }

    private (List<string> Outputs, int[] PerChunkTokens, int TotalTokens) TranslateChunksWithTokenCounts(
        List<SourceChunk> chunks,
        IReadOnlyList<GlossaryEntry>? glossary,
        TranslationRequestOptions? requestOptions)
    {
        var compiledGlossary = TextChunker.PrepareGlossary(NormalizeGlossary(glossary));
        var results = new string[chunks.Count];
        var perChunkTokens = new int[chunks.Count];
        int totalOutputTokens = 0;

        if (compiledGlossary is null)
        {
            var uniqueMap = new Dictionary<string, int>(chunks.Count, StringComparer.Ordinal);
            var uniqueTexts = new List<string>(chunks.Count);
            var chunkUniqueIds = new int[chunks.Count];

            for (int i = 0; i < chunks.Count; i++)
                chunkUniqueIds[i] = RegisterUniqueText(chunks[i].Text, uniqueMap, uniqueTexts);

            var (uniqueOutputs, uniqueTokenCounts) = RunUniqueBatches(uniqueTexts, requestOptions);
            for (int i = 0; i < chunks.Count; i++)
            {
                int uniqueId = chunkUniqueIds[i];
                results[i] = uniqueOutputs[uniqueId];
                perChunkTokens[i] = uniqueTokenCounts[uniqueId];
                totalOutputTokens += uniqueTokenCounts[uniqueId];
            }

            return ([.. results], perChunkTokens, totalOutputTokens);
        }

        // First pass: split dense chunks at sentence/clause punctuation so each sub-chunk fits within P0X–P7X.
        var expandedChunks = new List<SourceChunk>(chunks.Count);
        var parentChunkIndices = new List<int>(chunks.Count);
        bool anyExpanded = false;

        for (int i = 0; i < chunks.Count; i++)
        {
            var srcChunk = chunks[i];
            var pieces = GlossaryPlaceholders.SplitToTermBudget(srcChunk.Text, compiledGlossary);
            if (pieces.Count > 1)
                anyExpanded = true;

            foreach (string piece in pieces)
            {
                expandedChunks.Add(new SourceChunk(piece, srcChunk.LineIndex));
                parentChunkIndices.Add(i);
            }
        }

        var expandedResults = anyExpanded ? new string[expandedChunks.Count] : results;
        var expandedTokens = anyExpanded ? new int[expandedChunks.Count] : perChunkTokens;

        // Second pass: rewrite eligible chunks with compact P0X–P7X placeholders to keep full sentence context.
        var placeholderPlans = new PlaceholderPlan?[expandedChunks.Count];
        var primaryMap = new Dictionary<string, int>(expandedChunks.Count, StringComparer.Ordinal);
        var primaryTexts = new List<string>(expandedChunks.Count);
        var primaryRequests = new List<(int SubIndex, int UniqueId)>(expandedChunks.Count);
        var fallbackSubIndices = new List<int>();

        for (int i = 0; i < expandedChunks.Count; i++)
        {
            string sourceText = expandedChunks[i].Text;
            if (!GlossaryPlaceholders.TryPrepare(sourceText, compiledGlossary, out var plan))
            {
                fallbackSubIndices.Add(i);
                continue;
            }

            placeholderPlans[i] = plan;
            string modelInput = plan is null ? sourceText : plan.Text;
            primaryRequests.Add((i, RegisterUniqueText(modelInput, primaryMap, primaryTexts)));
        }

        if (primaryRequests.Count > 0)
        {
            var (uniqueOutputs, uniqueTokenCounts) = RunUniqueBatches(primaryTexts, requestOptions);
            foreach (var (subIndex, uniqueId) in primaryRequests)
            {
                int tokCount = uniqueTokenCounts[uniqueId];
                expandedTokens[subIndex] += tokCount;
                totalOutputTokens += tokCount;

                string output = uniqueOutputs[uniqueId];
                var plan = placeholderPlans[subIndex];
                if (plan is null)
                {
                    expandedResults[subIndex] = output;
                }
                else if (GlossaryPlaceholders.TryRestore(output, plan, out string restored))
                {
                    expandedResults[subIndex] = restored;
                }
                else
                {
                    // Strict verification failed for this sub-chunk; fall back to SplitByGlossary below.
                    fallbackSubIndices.Add(subIndex);
                }
            }
        }

        // Third pass (fallback): only indivisible clauses > 8 distinct terms, P\d+X collisions, or failed verifications.
        if (fallbackSubIndices.Count > 0)
        {
            totalOutputTokens += TranslateSplitChunks(
                expandedChunks,
                fallbackSubIndices,
                compiledGlossary,
                requestOptions,
                expandedResults,
                expandedTokens);
        }

        if (!anyExpanded)
            return ([.. results], perChunkTokens, totalOutputTokens);

        var grouped = new List<string>[chunks.Count];
        for (int i = 0; i < expandedChunks.Count; i++)
        {
            int parent = parentChunkIndices[i];
            grouped[parent] ??= [];
            grouped[parent].Add(expandedResults[i].Trim());
            perChunkTokens[parent] += expandedTokens[i];
        }

        for (int i = 0; i < chunks.Count; i++)
            results[i] = grouped[i] is { Count: > 0 } parts ? string.Join(" ", parts) : string.Empty;

        return ([.. results], perChunkTokens, totalOutputTokens);
    }

    private int TranslateSplitChunks(
        List<SourceChunk> chunks,
        List<int> chunkIndices,
        CompiledGlossary compiledGlossary,
        TranslationRequestOptions? requestOptions,
        string[] results,
        int[] perChunkTokens)
    {
        var chunkPieces = new List<(string? Text, bool IsGlossary)>[chunkIndices.Count];
        var requests = new List<(int LocalIndex, int PieceIndex, int UniqueId)>(chunkIndices.Count);
        var uniqueMap = new Dictionary<string, int>(chunkIndices.Count, StringComparer.Ordinal);
        var uniqueTexts = new List<string>(chunkIndices.Count);

        for (int localIndex = 0; localIndex < chunkIndices.Count; localIndex++)
        {
            int chunkIndex = chunkIndices[localIndex];
            var split = TextChunker.SplitByGlossary(chunks[chunkIndex].Text, compiledGlossary);
            var pieceList = new List<(string? Text, bool IsGlossary)>(split.Count);

            foreach (var (part, replacement) in split)
            {
                if (replacement is not null)
                {
                    pieceList.Add((replacement, true));
                }
                else if (TextChunker.TryTranslatePunctuationOnly(part, out string mappedPunct))
                {
                    pieceList.Add((mappedPunct, false));
                }
                else
                {
                    pieceList.Add((null, false));
                    requests.Add((localIndex, pieceList.Count - 1, RegisterUniqueText(part, uniqueMap, uniqueTexts)));
                }
            }

            chunkPieces[localIndex] = pieceList;
        }

        int fallbackTokens = 0;
        if (uniqueTexts.Count > 0)
        {
            var (uniqueOutputs, uniqueTokenCounts) = RunUniqueBatches(uniqueTexts, requestOptions);
            foreach (var (localIndex, pieceIndex, uniqueId) in requests)
            {
                chunkPieces[localIndex][pieceIndex] = (uniqueOutputs[uniqueId], false);
                int tokCount = uniqueTokenCounts[uniqueId];
                perChunkTokens[chunkIndices[localIndex]] += tokCount;
                fallbackTokens += tokCount;
            }
        }

        for (int localIndex = 0; localIndex < chunkIndices.Count; localIndex++)
        {
            int chunkIndex = chunkIndices[localIndex];
            var pieces = chunkPieces[localIndex];
            if (pieces.Count == 1)
            {
                results[chunkIndex] = pieces[0].Text ?? string.Empty;
                continue;
            }

            var normalized = new List<(string, bool)>(pieces.Count);
            foreach (var (text, isGlossary) in pieces)
                normalized.Add((text ?? string.Empty, isGlossary));

            results[chunkIndex] = TextChunker.JoinTranslatedParts(normalized);
        }

        return fallbackTokens;
    }

    private static int RegisterUniqueText(
        string text,
        Dictionary<string, int> uniqueMap,
        List<string> uniqueTexts)
    {
        if (!uniqueMap.TryGetValue(text, out int uniqueId))
        {
            uniqueId = uniqueTexts.Count;
            uniqueMap[text] = uniqueId;
            uniqueTexts.Add(text);
        }
        return uniqueId;
    }

    private (string[] Outputs, int[] TokenCounts) RunUniqueBatches(
        List<string> uniqueTexts,
        TranslationRequestOptions? requestOptions)
    {
        var uniqueOutputs = new string[uniqueTexts.Count];
        var uniqueTokenCounts = new int[uniqueTexts.Count];
        if (uniqueTexts.Count == 0)
            return (uniqueOutputs, uniqueTokenCounts);

        var encodedUnique = new int[uniqueTexts.Count][];
        for (int i = 0; i < uniqueTexts.Count; i++)
            encodedUnique[i] = _tokenizer.Encode(uniqueTexts[i], addSpecialTokens: true);

        var sortedOrder = OrderByLengthDescending(encodedUnique);

        int batchSize = Math.Max(1, requestOptions?.BatchSize ?? _options.BatchSize);
        int maxNewTokens = Math.Clamp(requestOptions?.MaxNewTokens ?? _options.MaxNewTokens, 1, 1024);
        int numBeams = Math.Clamp(requestOptions?.NumBeams ?? _options.NumBeams, 1, 16);

        for (int start = 0; start < sortedOrder.Length; start += batchSize)
        {
            int count = Math.Min(batchSize, sortedOrder.Length - start);
            var batchEncoded = new int[count][];
            for (int i = 0; i < count; i++)
                batchEncoded[i] = encodedUnique[sortedOrder[start + i]];

            var (batchOutputs, batchTokenCounts) = GenerateBatchFromEncoded(batchEncoded, maxNewTokens, numBeams);

            for (int i = 0; i < count; i++)
            {
                int uniqueId = sortedOrder[start + i];
                uniqueOutputs[uniqueId] = batchOutputs[i];
                uniqueTokenCounts[uniqueId] = batchTokenCounts[i];
            }
        }

        return (uniqueOutputs, uniqueTokenCounts);
    }

    private (string[] Outputs, int[] TokenCounts) GenerateBatchFromEncoded(
        int[][] encodedList,
        int maxNewTokens,
        int numBeams)
    {
        if (encodedList.Length == 0)
            return ([], []);

        int batchSize = encodedList.Length;
        int maxSrcLen = 0;
        for (int b = 0; b < batchSize; b++)
        {
            if (encodedList[b].Length > maxSrcLen)
                maxSrcLen = encodedList[b].Length;
        }

        int effectiveMaxNewTokens = ComputeDynamicMaxNewTokens(maxSrcLen, maxNewTokens);
        int totalEncElems = batchSize * maxSrcLen;

        long[] encInputIds = ArrayPool<long>.Shared.Rent(totalEncElems);
        long[] encAttnMask = ArrayPool<long>.Shared.Rent(totalEncElems);
        long[] step0Ids = ArrayPool<long>.Shared.Rent(batchSize);

        try
        {
            encInputIds.AsSpan(0, totalEncElems).Fill(_tokenizer.PadTokenId);
            encAttnMask.AsSpan(0, totalEncElems).Clear();
            step0Ids.AsSpan(0, batchSize).Fill(_tokenizer.DecoderStartTokenId);

            for (int b = 0; b < batchSize; b++)
            {
                var ids = encodedList[b];
                int rowOffset = b * maxSrcLen;
                for (int i = 0; i < ids.Length; i++)
                {
                    encInputIds[rowOffset + i] = ids[i];
                    encAttnMask[rowOffset + i] = 1;
                }
            }

            // 1. Run encoder and feed encoder hidden states directly into decoder step 0 (zero copy).
            IDisposableReadOnlyCollection<OrtValue> step0Outputs;
            using (var encInputVal = OrtValue.CreateTensorValueFromMemory(
                OrtMemoryInfo.DefaultInstance,
                encInputIds.AsMemory(0, totalEncElems),
                [batchSize, maxSrcLen]))
            using (var encMaskVal = OrtValue.CreateTensorValueFromMemory(
                OrtMemoryInfo.DefaultInstance,
                encAttnMask.AsMemory(0, totalEncElems),
                [batchSize, maxSrcLen]))
            using (var encOutputs = _encoderSession.Run(
                _runOptions,
                EncoderInputNames,
                [encInputVal, encMaskVal],
                _encoderSession.OutputNames))
            using (var decIdVal = OrtValue.CreateTensorValueFromMemory(
                OrtMemoryInfo.DefaultInstance,
                step0Ids.AsMemory(0, batchSize),
                [batchSize, 1]))
            {
                step0Outputs = _decoderSession.Run(
                    _runOptions,
                    DecoderInputNames,
                    [encMaskVal, decIdVal, encOutputs[0]],
                    _decoderSession.OutputNames);
            }

            ArrayPool<long>.Shared.Return(encInputIds);
            encInputIds = [];
            ArrayPool<long>.Shared.Return(step0Ids);
            step0Ids = [];

            int[][] generatedIds;
            using (step0Outputs)
            {
                generatedIds = numBeams == 1
                    ? RunGreedyDecode(batchSize, maxSrcLen, effectiveMaxNewTokens, encAttnMask.AsSpan(0, totalEncElems), step0Outputs)
                    : RunBeamSearchDecode(batchSize, numBeams, maxSrcLen, effectiveMaxNewTokens, encAttnMask.AsSpan(0, totalEncElems), step0Outputs);
            }

            var decoded = new string[batchSize];
            var tokenCounts = new int[batchSize];
            for (int b = 0; b < batchSize; b++)
            {
                tokenCounts[b] = generatedIds[b].Length;
                decoded[b] = _tokenizer.Decode(generatedIds[b], skipSpecialTokens: true);
            }

            return (decoded, tokenCounts);
        }
        finally
        {
            if (encInputIds.Length > 0)
                ArrayPool<long>.Shared.Return(encInputIds);
            if (step0Ids.Length > 0)
                ArrayPool<long>.Shared.Return(step0Ids);
            ArrayPool<long>.Shared.Return(encAttnMask);
        }
    }

    private int[][] RunGreedyDecode(
        int batchSize,
        int maxSrcLen,
        int maxNewTokens,
        ReadOnlySpan<long> encAttnMask,
        IDisposableReadOnlyCollection<OrtValue> step0Outputs)
    {
        int vocabSize = _tokenizer.VocabSize;
        int eosId = _tokenizer.EosTokenId;
        int? forcedEosId = _tokenizer.ForcedEosTokenId;

        var sequences = new List<int>[batchSize];
        for (int b = 0; b < batchSize; b++)
            sequences[b] = new List<int>(Math.Min(64, maxNewTokens));

        var activeOrigIndices = new int[batchSize];
        var nextOrigIndices = new int[batchSize];
        var keepPositions = new int[batchSize];
        var nextDecInputIds = new long[batchSize];

        int activeBatch = 0;
        ReadOnlySpan<float> step0Logits = step0Outputs[0].GetTensorDataAsSpan<float>();
        for (int b = 0; b < batchSize; b++)
        {
            int nextToken = (maxNewTokens == 1 && forcedEosId.HasValue)
                ? forcedEosId.Value
                : TensorMath.ArgMax(step0Logits.Slice(b * vocabSize, vocabSize));

            sequences[b].Add(nextToken);
            if (nextToken == eosId)
                continue;

            keepPositions[activeBatch] = b;
            nextOrigIndices[activeBatch] = b;
            nextDecInputIds[activeBatch] = nextToken;
            activeBatch++;
        }

        if (activeBatch == 0 || maxNewTokens <= 1)
            return BuildSequenceArrays(sequences);

        Array.Copy(nextOrigIndices, activeOrigIndices, activeBatch);

        var stepInputValues = new OrtValue[2 + _decoderLayers * 4];
        var ownedEncKeyOrts = new OrtValue?[_decoderLayers];
        var ownedEncValOrts = new OrtValue?[_decoderLayers];
        var ownedEncKeyBufs = new float[_decoderLayers][];
        var ownedEncValBufs = new float[_decoderLayers][];
        var ownedDecKeyOrts = new OrtValue?[_decoderLayers];
        var ownedDecValOrts = new OrtValue?[_decoderLayers];
        var ownedDecKeyBufs = new float[_decoderLayers][];
        var ownedDecValBufs = new float[_decoderLayers][];

        long[] decInputIdsBuf = ArrayPool<long>.Shared.Rent(activeBatch);
        long[] maskBuf = ArrayPool<long>.Shared.Rent(activeBatch * maxSrcLen);
        OrtValue? maskOrt = null;
        OrtValue? idOrt = null;
        IDisposableReadOnlyCollection<OrtValue>? prevStepOutputs = null;

        try
        {
            nextDecInputIds.AsSpan(0, activeBatch).CopyTo(decInputIdsBuf);
            idOrt = OrtValue.CreateTensorValueFromMemory(
                OrtMemoryInfo.DefaultInstance,
                decInputIdsBuf.AsMemory(0, activeBatch),
                [activeBatch, 1]);

            if (activeBatch == batchSize)
            {
                encAttnMask.CopyTo(maskBuf);
                maskOrt = OrtValue.CreateTensorValueFromMemory(
                    OrtMemoryInfo.DefaultInstance,
                    maskBuf.AsMemory(0, activeBatch * maxSrcLen),
                    [activeBatch, maxSrcLen]);

                // Zero-copy initial wire directly from step0Outputs.
                for (int l = 0; l < _decoderLayers; l++)
                {
                    int srcBase = 1 + l * 4;
                    int dstBase = 2 + l * 4;
                    stepInputValues[dstBase] = step0Outputs[srcBase];
                    stepInputValues[dstBase + 1] = step0Outputs[srcBase + 1];
                    stepInputValues[dstBase + 2] = step0Outputs[srcBase + 2];
                    stepInputValues[dstBase + 3] = step0Outputs[srcBase + 3];
                }
            }
            else
            {
                ReadOnlySpan<int> keepSpan = keepPositions.AsSpan(0, activeBatch);
                TensorMath.GatherBatchRows(encAttnMask, batchSize, keepSpan, maskBuf.AsSpan(0, activeBatch * maxSrcLen));
                maskOrt = OrtValue.CreateTensorValueFromMemory(
                    OrtMemoryInfo.DefaultInstance,
                    maskBuf.AsMemory(0, activeBatch * maxSrcLen),
                    [activeBatch, maxSrcLen]);

                for (int l = 0; l < _decoderLayers; l++)
                {
                    int srcBase = 1 + l * 4;
                    int dstBase = 2 + l * 4;

                    var (dkOrt, dkBuf) = GatherOrtTensor(step0Outputs[srcBase], batchSize, keepSpan);
                    var (dvOrt, dvBuf) = GatherOrtTensor(step0Outputs[srcBase + 1], batchSize, keepSpan);
                    var (ekOrt, ekBuf) = GatherOrtTensor(step0Outputs[srcBase + 2], batchSize, keepSpan);
                    var (evOrt, evBuf) = GatherOrtTensor(step0Outputs[srcBase + 3], batchSize, keepSpan);

                    ownedDecKeyOrts[l] = dkOrt;
                    ownedDecKeyBufs[l] = dkBuf;
                    ownedDecValOrts[l] = dvOrt;
                    ownedDecValBufs[l] = dvBuf;
                    ownedEncKeyOrts[l] = ekOrt;
                    ownedEncKeyBufs[l] = ekBuf;
                    ownedEncValOrts[l] = evOrt;
                    ownedEncValBufs[l] = evBuf;

                    stepInputValues[dstBase] = dkOrt;
                    stepInputValues[dstBase + 1] = dvOrt;
                    stepInputValues[dstBase + 2] = ekOrt;
                    stepInputValues[dstBase + 3] = evOrt;
                }
            }

            stepInputValues[0] = maskOrt;
            stepInputValues[1] = idOrt;

            for (int step = 1; step < maxNewTokens; step++)
            {
                var currentOutputs = _decoderWithPastSession.Run(
                    _runOptions,
                    _decoderWithPastInputNames,
                    stepInputValues,
                    _decoderWithPastSession.OutputNames);

                bool disposeCurrent = true;
                try
                {
                    bool isLastStep = step == maxNewTokens - 1;
                    int newActive = 0;
                    ReadOnlySpan<float> stepLogits = currentOutputs[0].GetTensorDataAsSpan<float>();

                    for (int pos = 0; pos < activeBatch; pos++)
                    {
                        int origB = activeOrigIndices[pos];
                        int nextToken = (isLastStep && forcedEosId.HasValue)
                            ? forcedEosId.Value
                            : TensorMath.ArgMax(stepLogits.Slice(pos * vocabSize, vocabSize));

                        sequences[origB].Add(nextToken);
                        if (nextToken == eosId)
                            continue;

                        keepPositions[newActive] = pos;
                        nextOrigIndices[newActive] = origB;
                        nextDecInputIds[newActive] = nextToken;
                        newActive++;
                    }

                    if (newActive == 0 || isLastStep)
                        break;

                    if (newActive == activeBatch)
                    {
                        // Zero-copy KV-cache chaining when active batch size is unchanged.
                        nextDecInputIds.AsSpan(0, activeBatch).CopyTo(decInputIdsBuf);
                        DisposeAndReturnLayerBuffers(ownedDecKeyOrts, ownedDecValOrts, ownedDecKeyBufs, ownedDecValBufs);

                        for (int l = 0; l < _decoderLayers; l++)
                        {
                            int srcBase = 1 + l * 2;
                            int dstBase = 2 + l * 4;
                            stepInputValues[dstBase] = currentOutputs[srcBase];
                            stepInputValues[dstBase + 1] = currentOutputs[srcBase + 1];
                        }

                        prevStepOutputs?.Dispose();
                        prevStepOutputs = currentOutputs;
                        disposeCurrent = false;
                    }
                    else
                    {
                        // Shrink active batch by compacting mask, encoder KV, and decoder KV.
                        ReadOnlySpan<int> keepSpan = keepPositions.AsSpan(0, newActive);
                        long[] newMaskBuf = ArrayPool<long>.Shared.Rent(newActive * maxSrcLen);
                        TensorMath.GatherBatchRows(
                            maskBuf.AsSpan(0, activeBatch * maxSrcLen),
                            activeBatch,
                            keepSpan,
                            newMaskBuf.AsSpan(0, newActive * maxSrcLen));

                        var newEncKeyBufs = new float[_decoderLayers][];
                        var newEncValBufs = new float[_decoderLayers][];
                        var newEncKeyShapes = new long[_decoderLayers][];
                        var newEncValShapes = new long[_decoderLayers][];
                        var newDecKeyBufs = new float[_decoderLayers][];
                        var newDecValBufs = new float[_decoderLayers][];
                        var newDecKeyShapes = new long[_decoderLayers][];
                        var newDecValShapes = new long[_decoderLayers][];

                        for (int l = 0; l < _decoderLayers; l++)
                        {
                            int srcDecBase = 1 + l * 2;
                            int srcEncBase = 2 + l * 4 + 2;

                            (newEncKeyBufs[l], newEncKeyShapes[l]) = GatherToPooledArray(stepInputValues[srcEncBase], activeBatch, keepSpan);
                            (newEncValBufs[l], newEncValShapes[l]) = GatherToPooledArray(stepInputValues[srcEncBase + 1], activeBatch, keepSpan);
                            (newDecKeyBufs[l], newDecKeyShapes[l]) = GatherToPooledArray(currentOutputs[srcDecBase], activeBatch, keepSpan);
                            (newDecValBufs[l], newDecValShapes[l]) = GatherToPooledArray(currentOutputs[srcDecBase + 1], activeBatch, keepSpan);
                        }

                        // Dispose all existing OrtValues before returning pooled backing arrays.
                        maskOrt.Dispose();
                        maskOrt = null;
                        idOrt.Dispose();
                        idOrt = null;
                        DisposeAndReturnLayerBuffers(ownedEncKeyOrts, ownedEncValOrts, ownedEncKeyBufs, ownedEncValBufs);
                        DisposeAndReturnLayerBuffers(ownedDecKeyOrts, ownedDecValOrts, ownedDecKeyBufs, ownedDecValBufs);
                        prevStepOutputs?.Dispose();
                        prevStepOutputs = null;
                        currentOutputs.Dispose();
                        disposeCurrent = false;

                        ArrayPool<long>.Shared.Return(maskBuf);
                        maskBuf = newMaskBuf;
                        nextDecInputIds.AsSpan(0, newActive).CopyTo(decInputIdsBuf);

                        maskOrt = OrtValue.CreateTensorValueFromMemory(
                            OrtMemoryInfo.DefaultInstance,
                            maskBuf.AsMemory(0, newActive * maxSrcLen),
                            [newActive, maxSrcLen]);
                        idOrt = OrtValue.CreateTensorValueFromMemory(
                            OrtMemoryInfo.DefaultInstance,
                            decInputIdsBuf.AsMemory(0, newActive),
                            [newActive, 1]);

                        stepInputValues[0] = maskOrt;
                        stepInputValues[1] = idOrt;

                        for (int l = 0; l < _decoderLayers; l++)
                        {
                            ownedEncKeyBufs[l] = newEncKeyBufs[l];
                            ownedEncValBufs[l] = newEncValBufs[l];
                            ownedDecKeyBufs[l] = newDecKeyBufs[l];
                            ownedDecValBufs[l] = newDecValBufs[l];

                            int ekLen = ComputeElementCount(newEncKeyShapes[l]);
                            int evLen = ComputeElementCount(newEncValShapes[l]);
                            int dkLen = ComputeElementCount(newDecKeyShapes[l]);
                            int dvLen = ComputeElementCount(newDecValShapes[l]);

                            var ekOrt = OrtValue.CreateTensorValueFromMemory(OrtMemoryInfo.DefaultInstance, newEncKeyBufs[l].AsMemory(0, ekLen), newEncKeyShapes[l]);
                            var evOrt = OrtValue.CreateTensorValueFromMemory(OrtMemoryInfo.DefaultInstance, newEncValBufs[l].AsMemory(0, evLen), newEncValShapes[l]);
                            var dkOrt = OrtValue.CreateTensorValueFromMemory(OrtMemoryInfo.DefaultInstance, newDecKeyBufs[l].AsMemory(0, dkLen), newDecKeyShapes[l]);
                            var dvOrt = OrtValue.CreateTensorValueFromMemory(OrtMemoryInfo.DefaultInstance, newDecValBufs[l].AsMemory(0, dvLen), newDecValShapes[l]);

                            ownedEncKeyOrts[l] = ekOrt;
                            ownedEncValOrts[l] = evOrt;
                            ownedDecKeyOrts[l] = dkOrt;
                            ownedDecValOrts[l] = dvOrt;

                            int dstBase = 2 + l * 4;
                            stepInputValues[dstBase] = dkOrt;
                            stepInputValues[dstBase + 1] = dvOrt;
                            stepInputValues[dstBase + 2] = ekOrt;
                            stepInputValues[dstBase + 3] = evOrt;
                        }

                        activeBatch = newActive;
                        Array.Copy(nextOrigIndices, activeOrigIndices, activeBatch);
                    }
                }
                finally
                {
                    if (disposeCurrent)
                        currentOutputs.Dispose();
                }
            }
        }
        finally
        {
            maskOrt?.Dispose();
            idOrt?.Dispose();
            DisposeAndReturnLayerBuffers(ownedEncKeyOrts, ownedEncValOrts, ownedEncKeyBufs, ownedEncValBufs);
            DisposeAndReturnLayerBuffers(ownedDecKeyOrts, ownedDecValOrts, ownedDecKeyBufs, ownedDecValBufs);
            prevStepOutputs?.Dispose();
            ArrayPool<long>.Shared.Return(decInputIdsBuf);
            ArrayPool<long>.Shared.Return(maskBuf);
        }

        return BuildSequenceArrays(sequences);
    }

    private int[][] RunBeamSearchDecode(
        int batchSize,
        int numBeams,
        int maxSrcLen,
        int maxNewTokens,
        ReadOnlySpan<long> encAttnMask,
        IDisposableReadOnlyCollection<OrtValue> step0Outputs)
    {
        int vocabSize = _tokenizer.VocabSize;
        int eosId = _tokenizer.EosTokenId;
        int padId = _tokenizer.PadTokenId;
        int? forcedEosId = _tokenizer.ForcedEosTokenId;
        float lengthPenalty = _options.LengthPenalty;
        int batchBeams = batchSize * numBeams;
        int topKCount = 2 * numBeams;

        var hypotheses = new BeamHypotheses[batchSize];
        var batchDone = new bool[batchSize];
        for (int b = 0; b < batchSize; b++)
            hypotheses[b] = new BeamHypotheses(numBeams, lengthPenalty);

        var nodePool = new List<BeamNode>(batchBeams * Math.Min(32, maxNewTokens));
        var beamNodeIds = new int[batchBeams];
        var nextBeamNodeIds = new int[batchBeams];
        var beamScores = new float[batchBeams];
        var nextBeamScores = new float[batchBeams];
        var nextInputIds = new long[batchBeams];
        var activeOrigIndices = new int[batchSize];
        var nextOrigIndices = new int[batchSize];
        var keepActivePositions = new int[batchSize];
        var parentBeamIndices = new int[batchBeams];
        var selectedBeamRows = new int[batchBeams];
        var candidates = new List<(int BeamOffset, int TokenId, float Score)>(numBeams * topKCount);

        float[] scratchLogits = ArrayPool<float>.Shared.Rent(vocabSize);
        long[]? maskBuf = null;
        long[]? decInputIdsBuf = null;
        OrtValue? maskOrt = null;
        OrtValue? idOrt = null;
        var ownedEncKeyOrts = new OrtValue?[_decoderLayers];
        var ownedEncValOrts = new OrtValue?[_decoderLayers];
        var ownedEncKeyBufs = new float[_decoderLayers][];
        var ownedEncValBufs = new float[_decoderLayers][];
        var ownedDecKeyOrts = new OrtValue?[_decoderLayers];
        var ownedDecValOrts = new OrtValue?[_decoderLayers];
        var ownedDecKeyBufs = new float[_decoderLayers][];
        var ownedDecValBufs = new float[_decoderLayers][];
        IDisposableReadOnlyCollection<OrtValue>? prevStepOutputs = null;

        try
        {
            Span<(int Index, float Value)> topBuf = topKCount <= 64
                ? stackalloc (int Index, float Value)[topKCount]
                : new (int Index, float Value)[topKCount];

            ReadOnlySpan<float> step0Logits = step0Outputs[0].GetTensorDataAsSpan<float>();
            int activeBatch = 0;

            for (int b = 0; b < batchSize; b++)
            {
                var rowLogits = step0Logits.Slice(b * vocabSize, vocabSize);
                float logSumExp = TensorMath.LogSumExp(rowLogits, scratchLogits.AsSpan(0, vocabSize));
                TensorMath.TopK(rowLogits, topBuf);

                int beamIdx = 0;
                for (int t = 0; t < topKCount; t++)
                {
                    var (tokenId, logit) = topBuf[t];
                    if (tokenId < 0)
                        break;

                    float score = logit - logSumExp;
                    if (tokenId == eosId)
                    {
                        if (beamIdx < numBeams)
                            hypotheses[b].Add([eosId], score);
                        continue;
                    }

                    int row = activeBatch * numBeams + beamIdx;
                    beamScores[row] = score;
                    beamNodeIds[row] = nodePool.Count;
                    nodePool.Add(new BeamNode(-1, tokenId, 1));
                    nextInputIds[row] = tokenId;
                    beamIdx++;
                    if (beamIdx == numBeams)
                        break;
                }

                while (beamIdx < numBeams)
                {
                    int row = activeBatch * numBeams + beamIdx;
                    beamScores[row] = -1e9f;
                    beamNodeIds[row] = nodePool.Count;
                    nodePool.Add(new BeamNode(-1, padId, 1));
                    nextInputIds[row] = padId;
                    beamIdx++;
                }

                if (hypotheses[b].IsDone(beamScores[activeBatch * numBeams], curLen: 2))
                    batchDone[b] = true;

                if (!batchDone[b])
                {
                    activeOrigIndices[activeBatch] = b;
                    activeBatch++;
                }
            }

            if (activeBatch == 0 || maxNewTokens <= 1)
            {
                return FinalizeBeamResults(batchSize, numBeams, activeBatch, activeOrigIndices, batchDone, hypotheses, nodePool, beamNodeIds, beamScores);
            }

            int activeRows = activeBatch * numBeams;
            var expandIndices = new int[batchBeams];
            for (int p = 0; p < activeBatch; p++)
            {
                int origB = activeOrigIndices[p];
                int rowBase = p * numBeams;
                for (int k = 0; k < numBeams; k++)
                    expandIndices[rowBase + k] = origB;
            }
            ReadOnlySpan<int> expandSpan = expandIndices.AsSpan(0, activeRows);

            maskBuf = ArrayPool<long>.Shared.Rent(activeRows * maxSrcLen);
            decInputIdsBuf = ArrayPool<long>.Shared.Rent(activeRows);

            TensorMath.GatherBatchRows(encAttnMask, batchSize, expandSpan, maskBuf.AsSpan(0, activeRows * maxSrcLen));
            nextInputIds.AsSpan(0, activeRows).CopyTo(decInputIdsBuf);

            maskOrt = OrtValue.CreateTensorValueFromMemory(
                OrtMemoryInfo.DefaultInstance,
                maskBuf.AsMemory(0, activeRows * maxSrcLen),
                [activeRows, maxSrcLen]);
            idOrt = OrtValue.CreateTensorValueFromMemory(
                OrtMemoryInfo.DefaultInstance,
                decInputIdsBuf.AsMemory(0, activeRows),
                [activeRows, 1]);

            var stepInputValues = new OrtValue[2 + _decoderLayers * 4];
            stepInputValues[0] = maskOrt;
            stepInputValues[1] = idOrt;

            for (int l = 0; l < _decoderLayers; l++)
            {
                int srcBase = 1 + l * 4;
                int dstBase = 2 + l * 4;

                var (dkOrt, dkBuf) = GatherOrtTensor(step0Outputs[srcBase], batchSize, expandSpan);
                var (dvOrt, dvBuf) = GatherOrtTensor(step0Outputs[srcBase + 1], batchSize, expandSpan);
                var (ekOrt, ekBuf) = GatherOrtTensor(step0Outputs[srcBase + 2], batchSize, expandSpan);
                var (evOrt, evBuf) = GatherOrtTensor(step0Outputs[srcBase + 3], batchSize, expandSpan);

                ownedDecKeyOrts[l] = dkOrt;
                ownedDecKeyBufs[l] = dkBuf;
                ownedDecValOrts[l] = dvOrt;
                ownedDecValBufs[l] = dvBuf;
                ownedEncKeyOrts[l] = ekOrt;
                ownedEncKeyBufs[l] = ekBuf;
                ownedEncValOrts[l] = evOrt;
                ownedEncValBufs[l] = evBuf;

                stepInputValues[dstBase] = dkOrt;
                stepInputValues[dstBase + 1] = dvOrt;
                stepInputValues[dstBase + 2] = ekOrt;
                stepInputValues[dstBase + 3] = evOrt;
            }

            for (int step = 1; step < maxNewTokens; step++)
            {
                var currentOutputs = _decoderWithPastSession.Run(
                    _runOptions,
                    _decoderWithPastInputNames,
                    stepInputValues,
                    _decoderWithPastSession.OutputNames);

                bool disposeCurrent = true;
                try
                {
                    bool isLastStep = step == maxNewTokens - 1;
                    ReadOnlySpan<float> stepLogits = currentOutputs[0].GetTensorDataAsSpan<float>();
                    int newActive = 0;

                    for (int pos = 0; pos < activeBatch; pos++)
                    {
                        int origB = activeOrigIndices[pos];
                        int rowBase = pos * numBeams;
                        candidates.Clear();

                        for (int k = 0; k < numBeams; k++)
                        {
                            int row = rowBase + k;
                            var rowLogits = stepLogits.Slice(row * vocabSize, vocabSize);
                            float logSumExp = TensorMath.LogSumExp(rowLogits, scratchLogits.AsSpan(0, vocabSize));

                            if (isLastStep && forcedEosId.HasValue)
                            {
                                int forcedId = forcedEosId.Value;
                                candidates.Add((k, forcedId, beamScores[row] + (rowLogits[forcedId] - logSumExp)));
                            }
                            else
                            {
                                TensorMath.TopK(rowLogits, topBuf);
                                for (int t = 0; t < topKCount; t++)
                                {
                                    var (tok, logit) = topBuf[t];
                                    if (tok < 0)
                                        break;
                                    candidates.Add((k, tok, beamScores[row] + (logit - logSumExp)));
                                }
                            }
                        }

                        candidates.Sort(CandidateScoreDescending);

                        int nextIdx = 0;
                        int seenCount = 0;
                        for (int c = 0; c < candidates.Count; c++)
                        {
                            var (beamOffset, tokenId, score) = candidates[c];
                            int parentRow = rowBase + beamOffset;
                            int parentNodeId = beamNodeIds[parentRow];

                            if (tokenId == eosId)
                            {
                                if (seenCount < numBeams)
                                {
                                    var finishedSeq = ReconstructSequence(nodePool, parentNodeId, eosId);
                                    hypotheses[origB].Add(finishedSeq, score);
                                }
                                seenCount++;
                                continue;
                            }

                            int outRow = rowBase + nextIdx;
                            parentBeamIndices[outRow] = parentRow;
                            nextBeamNodeIds[outRow] = nodePool.Count;
                            nodePool.Add(new BeamNode(parentNodeId, tokenId, nodePool[parentNodeId].Length + 1));
                            nextBeamScores[outRow] = score;
                            nextInputIds[outRow] = tokenId;

                            nextIdx++;
                            seenCount++;
                            if (nextIdx == numBeams)
                                break;
                        }

                        while (nextIdx < numBeams)
                        {
                            int outRow = rowBase + nextIdx;
                            parentBeamIndices[outRow] = rowBase;
                            nextBeamNodeIds[outRow] = beamNodeIds[rowBase];
                            nextBeamScores[outRow] = -1e9f;
                            nextInputIds[outRow] = padId;
                            nextIdx++;
                        }

                        if (hypotheses[origB].IsDone(nextBeamScores[rowBase], curLen: step + 2))
                            batchDone[origB] = true;

                        if (!batchDone[origB])
                        {
                            keepActivePositions[newActive] = pos;
                            nextOrigIndices[newActive] = origB;
                            newActive++;
                        }
                    }

                    if (newActive == 0 || isLastStep)
                    {
                        (beamNodeIds, nextBeamNodeIds) = (nextBeamNodeIds, beamNodeIds);
                        (beamScores, nextBeamScores) = (nextBeamScores, beamScores);
                        break;
                    }

                    int newActiveRows = newActive * numBeams;
                    bool shrunk = newActive < activeBatch;
                    bool isIdentity = !shrunk;

                    if (!shrunk)
                    {
                        for (int i = 0; i < activeRows; i++)
                        {
                            selectedBeamRows[i] = parentBeamIndices[i];
                            if (parentBeamIndices[i] != i)
                                isIdentity = false;
                        }

                        (beamNodeIds, nextBeamNodeIds) = (nextBeamNodeIds, beamNodeIds);
                        (beamScores, nextBeamScores) = (nextBeamScores, beamScores);
                        nextInputIds.AsSpan(0, activeRows).CopyTo(decInputIdsBuf);
                    }
                    else
                    {
                        for (int np = 0; np < newActive; np++)
                        {
                            int oldBase = keepActivePositions[np] * numBeams;
                            int newBase = np * numBeams;
                            for (int k = 0; k < numBeams; k++)
                            {
                                selectedBeamRows[newBase + k] = parentBeamIndices[oldBase + k];
                                beamNodeIds[newBase + k] = nextBeamNodeIds[oldBase + k];
                                beamScores[newBase + k] = nextBeamScores[oldBase + k];
                                decInputIdsBuf[newBase + k] = nextInputIds[oldBase + k];
                            }
                        }

                        Array.Copy(nextOrigIndices, activeOrigIndices, newActive);
                    }

                    ReadOnlySpan<int> selectedSpan = selectedBeamRows.AsSpan(0, newActiveRows);

                    if (!shrunk && isIdentity)
                    {
                        // Zero-copy KV-cache chaining when every beam stayed in its own slot.
                        DisposeAndReturnLayerBuffers(ownedDecKeyOrts, ownedDecValOrts, ownedDecKeyBufs, ownedDecValBufs);

                        for (int l = 0; l < _decoderLayers; l++)
                        {
                            int srcBase = 1 + l * 2;
                            int dstBase = 2 + l * 4;
                            stepInputValues[dstBase] = currentOutputs[srcBase];
                            stepInputValues[dstBase + 1] = currentOutputs[srcBase + 1];
                        }

                        prevStepOutputs?.Dispose();
                        prevStepOutputs = currentOutputs;
                        disposeCurrent = false;
                    }
                    else if (!shrunk)
                    {
                        // Single-pass pooled reorder directly from ONNX output spans.
                        var newDecKeyBufs = new float[_decoderLayers][];
                        var newDecValBufs = new float[_decoderLayers][];
                        var newDecKeyShapes = new long[_decoderLayers][];
                        var newDecValShapes = new long[_decoderLayers][];

                        for (int l = 0; l < _decoderLayers; l++)
                        {
                            int srcDecBase = 1 + l * 2;
                            (newDecKeyBufs[l], newDecKeyShapes[l]) = GatherToPooledArray(currentOutputs[srcDecBase], activeRows, selectedSpan);
                            (newDecValBufs[l], newDecValShapes[l]) = GatherToPooledArray(currentOutputs[srcDecBase + 1], activeRows, selectedSpan);
                        }

                        DisposeAndReturnLayerBuffers(ownedDecKeyOrts, ownedDecValOrts, ownedDecKeyBufs, ownedDecValBufs);
                        prevStepOutputs?.Dispose();
                        prevStepOutputs = null;
                        currentOutputs.Dispose();
                        disposeCurrent = false;

                        for (int l = 0; l < _decoderLayers; l++)
                        {
                            ownedDecKeyBufs[l] = newDecKeyBufs[l];
                            ownedDecValBufs[l] = newDecValBufs[l];

                            int dkLen = ComputeElementCount(newDecKeyShapes[l]);
                            int dvLen = ComputeElementCount(newDecValShapes[l]);

                            var dkOrt = OrtValue.CreateTensorValueFromMemory(OrtMemoryInfo.DefaultInstance, newDecKeyBufs[l].AsMemory(0, dkLen), newDecKeyShapes[l]);
                            var dvOrt = OrtValue.CreateTensorValueFromMemory(OrtMemoryInfo.DefaultInstance, newDecValBufs[l].AsMemory(0, dvLen), newDecValShapes[l]);

                            ownedDecKeyOrts[l] = dkOrt;
                            ownedDecValOrts[l] = dvOrt;

                            int dstBase = 2 + l * 4;
                            stepInputValues[dstBase] = dkOrt;
                            stepInputValues[dstBase + 1] = dvOrt;
                        }
                    }
                    else
                    {
                        // Compact mask + encoder KV and compact/reorder decoder KV in one pass.
                        BuildCompactBeamIndices(keepActivePositions.AsSpan(0, newActive), numBeams, expandIndices.AsSpan(0, newActiveRows));
                        ReadOnlySpan<int> encCompactSpan = expandIndices.AsSpan(0, newActiveRows);

                        long[] newMaskBuf = ArrayPool<long>.Shared.Rent(newActiveRows * maxSrcLen);
                        TensorMath.GatherBatchRows(
                            maskBuf.AsSpan(0, activeRows * maxSrcLen),
                            activeRows,
                            encCompactSpan,
                            newMaskBuf.AsSpan(0, newActiveRows * maxSrcLen));

                        var newEncKeyBufs = new float[_decoderLayers][];
                        var newEncValBufs = new float[_decoderLayers][];
                        var newEncKeyShapes = new long[_decoderLayers][];
                        var newEncValShapes = new long[_decoderLayers][];
                        var newDecKeyBufs = new float[_decoderLayers][];
                        var newDecValBufs = new float[_decoderLayers][];
                        var newDecKeyShapes = new long[_decoderLayers][];
                        var newDecValShapes = new long[_decoderLayers][];

                        for (int l = 0; l < _decoderLayers; l++)
                        {
                            int srcDecBase = 1 + l * 2;
                            int srcEncBase = 2 + l * 4 + 2;

                            (newEncKeyBufs[l], newEncKeyShapes[l]) = GatherToPooledArray(stepInputValues[srcEncBase], activeRows, encCompactSpan);
                            (newEncValBufs[l], newEncValShapes[l]) = GatherToPooledArray(stepInputValues[srcEncBase + 1], activeRows, encCompactSpan);
                            (newDecKeyBufs[l], newDecKeyShapes[l]) = GatherToPooledArray(currentOutputs[srcDecBase], activeRows, selectedSpan);
                            (newDecValBufs[l], newDecValShapes[l]) = GatherToPooledArray(currentOutputs[srcDecBase + 1], activeRows, selectedSpan);
                        }

                        maskOrt.Dispose();
                        maskOrt = null;
                        idOrt.Dispose();
                        idOrt = null;
                        DisposeAndReturnLayerBuffers(ownedEncKeyOrts, ownedEncValOrts, ownedEncKeyBufs, ownedEncValBufs);
                        DisposeAndReturnLayerBuffers(ownedDecKeyOrts, ownedDecValOrts, ownedDecKeyBufs, ownedDecValBufs);
                        prevStepOutputs?.Dispose();
                        prevStepOutputs = null;
                        currentOutputs.Dispose();
                        disposeCurrent = false;

                        ArrayPool<long>.Shared.Return(maskBuf);
                        maskBuf = newMaskBuf;

                        maskOrt = OrtValue.CreateTensorValueFromMemory(
                            OrtMemoryInfo.DefaultInstance,
                            maskBuf.AsMemory(0, newActiveRows * maxSrcLen),
                            [newActiveRows, maxSrcLen]);
                        idOrt = OrtValue.CreateTensorValueFromMemory(
                            OrtMemoryInfo.DefaultInstance,
                            decInputIdsBuf.AsMemory(0, newActiveRows),
                            [newActiveRows, 1]);

                        stepInputValues[0] = maskOrt;
                        stepInputValues[1] = idOrt;

                        for (int l = 0; l < _decoderLayers; l++)
                        {
                            ownedEncKeyBufs[l] = newEncKeyBufs[l];
                            ownedEncValBufs[l] = newEncValBufs[l];
                            ownedDecKeyBufs[l] = newDecKeyBufs[l];
                            ownedDecValBufs[l] = newDecValBufs[l];

                            int ekLen = ComputeElementCount(newEncKeyShapes[l]);
                            int evLen = ComputeElementCount(newEncValShapes[l]);
                            int dkLen = ComputeElementCount(newDecKeyShapes[l]);
                            int dvLen = ComputeElementCount(newDecValShapes[l]);

                            var ekOrt = OrtValue.CreateTensorValueFromMemory(OrtMemoryInfo.DefaultInstance, newEncKeyBufs[l].AsMemory(0, ekLen), newEncKeyShapes[l]);
                            var evOrt = OrtValue.CreateTensorValueFromMemory(OrtMemoryInfo.DefaultInstance, newEncValBufs[l].AsMemory(0, evLen), newEncValShapes[l]);
                            var dkOrt = OrtValue.CreateTensorValueFromMemory(OrtMemoryInfo.DefaultInstance, newDecKeyBufs[l].AsMemory(0, dkLen), newDecKeyShapes[l]);
                            var dvOrt = OrtValue.CreateTensorValueFromMemory(OrtMemoryInfo.DefaultInstance, newDecValBufs[l].AsMemory(0, dvLen), newDecValShapes[l]);

                            ownedEncKeyOrts[l] = ekOrt;
                            ownedEncValOrts[l] = evOrt;
                            ownedDecKeyOrts[l] = dkOrt;
                            ownedDecValOrts[l] = dvOrt;

                            int dstBase = 2 + l * 4;
                            stepInputValues[dstBase] = dkOrt;
                            stepInputValues[dstBase + 1] = dvOrt;
                            stepInputValues[dstBase + 2] = ekOrt;
                            stepInputValues[dstBase + 3] = evOrt;
                        }

                        activeBatch = newActive;
                        activeRows = newActiveRows;
                    }
                }
                finally
                {
                    if (disposeCurrent)
                        currentOutputs.Dispose();
                }
            }

            return FinalizeBeamResults(batchSize, numBeams, activeBatch, activeOrigIndices, batchDone, hypotheses, nodePool, beamNodeIds, beamScores);
        }
        finally
        {
            maskOrt?.Dispose();
            idOrt?.Dispose();
            DisposeAndReturnLayerBuffers(ownedEncKeyOrts, ownedEncValOrts, ownedEncKeyBufs, ownedEncValBufs);
            DisposeAndReturnLayerBuffers(ownedDecKeyOrts, ownedDecValOrts, ownedDecKeyBufs, ownedDecValBufs);
            prevStepOutputs?.Dispose();
            if (maskBuf is not null)
                ArrayPool<long>.Shared.Return(maskBuf);
            if (decInputIdsBuf is not null)
                ArrayPool<long>.Shared.Return(decInputIdsBuf);
            ArrayPool<float>.Shared.Return(scratchLogits);
        }
    }

    private static int[][] FinalizeBeamResults(
        int batchSize,
        int numBeams,
        int activeBatch,
        int[] activeOrigIndices,
        bool[] batchDone,
        BeamHypotheses[] hypotheses,
        List<BeamNode> nodePool,
        int[] beamNodeIds,
        float[] beamScores)
    {
        for (int pos = 0; pos < activeBatch; pos++)
        {
            int origB = activeOrigIndices[pos];
            if (batchDone[origB])
                continue;

            int rowBase = pos * numBeams;
            for (int k = 0; k < numBeams; k++)
            {
                int row = rowBase + k;
                hypotheses[origB].Add(ReconstructSequence(nodePool, beamNodeIds[row]), beamScores[row]);
            }
        }

        var results = new int[batchSize][];
        for (int b = 0; b < batchSize; b++)
            results[b] = hypotheses[b].BestSequence();
        return results;
    }

    private static int[][] BuildSequenceArrays(List<int>[] sequences)
    {
        var results = new int[sequences.Length][];
        for (int i = 0; i < sequences.Length; i++)
            results[i] = [.. sequences[i]];
        return results;
    }

    private static (float[] Buffer, long[] Shape) GatherToPooledArray(
        OrtValue source,
        int sourceBatchCount,
        ReadOnlySpan<int> selectedIndices)
    {
        var shape = source.GetTensorTypeAndShape().Shape;
        shape[0] = selectedIndices.Length;
        int elemCount = ComputeElementCount(shape);
        float[] buffer = ArrayPool<float>.Shared.Rent(elemCount);
        TensorMath.GatherBatchRows(
            source.GetTensorDataAsSpan<float>(),
            sourceBatchCount,
            selectedIndices,
            buffer.AsSpan(0, elemCount));
        return (buffer, shape);
    }

    private static (OrtValue Tensor, float[] Buffer) GatherOrtTensor(
        OrtValue source,
        int sourceBatchCount,
        ReadOnlySpan<int> selectedIndices)
    {
        var (buffer, shape) = GatherToPooledArray(source, sourceBatchCount, selectedIndices);
        int elemCount = ComputeElementCount(shape);
        try
        {
            var ort = OrtValue.CreateTensorValueFromMemory(
                OrtMemoryInfo.DefaultInstance,
                buffer.AsMemory(0, elemCount),
                shape);
            return (ort, buffer);
        }
        catch
        {
            ArrayPool<float>.Shared.Return(buffer);
            throw;
        }
    }

    private static int ComputeElementCount(long[] shape)
    {
        long total = 1;
        for (int i = 0; i < shape.Length; i++)
            total *= shape[i];
        return checked((int)total);
    }

    private static void DisposeAndReturnLayerBuffers(
        OrtValue?[] keyOrts,
        OrtValue?[] valOrts,
        float[][] keyBufs,
        float[][] valBufs)
    {
        for (int l = 0; l < keyOrts.Length; l++)
        {
            keyOrts[l]?.Dispose();
            keyOrts[l] = null;
            valOrts[l]?.Dispose();
            valOrts[l] = null;

            if (keyBufs[l] is { Length: > 0 } kb)
            {
                ArrayPool<float>.Shared.Return(kb);
                keyBufs[l] = [];
            }
            if (valBufs[l] is { Length: > 0 } vb)
            {
                ArrayPool<float>.Shared.Return(vb);
                valBufs[l] = [];
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _runOptions.Dispose();
        _encoderSession.Dispose();
        _decoderSession.Dispose();
        _decoderWithPastSession.Dispose();
    }
}
