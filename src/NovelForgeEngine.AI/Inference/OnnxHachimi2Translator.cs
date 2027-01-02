using System.Buffers;
using System.Diagnostics;
using Microsoft.ML.OnnxRuntime;

namespace NovelForgeEngine.AI;

/// <summary>
/// Executes Hachimi2 incremental 2-graph ONNX translation models (<c>encoder.onnx</c> + <c>decoder.onnx</c>)
/// with fused <c>cross_kv</c>/<c>past_kv</c> caches and in-graph beam parent gathering on CPU (INT8).
/// </summary>
internal sealed class OnnxHachimi2Translator : ITranslator
{
    private const int DefaultKvPlanes = 4;
    private const int DefaultAttentionHeads = 8;
    private const int DefaultHeadDim = 56;

    private static readonly string[] EncoderInputNames = ["input_ids", "attention_mask"];
    private static readonly string[] EncoderOutputNames = ["cross_kv"];
    private static readonly string[] DecoderInputNames =
    [
        "token",
        "attention_mask",
        "cross_kv",
        "source_index",
        "past_kv",
        "parent",
    ];
    private static readonly string[] DecoderOutputNames = ["logits", "present_kv"];

    private readonly TranslationOptions _options;
    private readonly MarianTokenizer _tokenizer;
    private readonly InferenceSession _encoderSession;
    private readonly InferenceSession _decoderSession;
    private readonly RunOptions _runOptions = new();
    private readonly int _kvPlanes;
    private readonly int _attentionHeads;
    private readonly int _headDim;

    /// <summary>
    /// Initializes a new translator instance and loads <c>encoder.onnx</c> and <c>decoder.onnx</c> from disk.
    /// </summary>
    /// <param name="options">Model directory and decoding configuration options.</param>
    public OnnxHachimi2Translator(TranslationOptions options)
    {
        _options = options;
        if (!Directory.Exists(options.ModelDirectory))
            throw new DirectoryNotFoundException($"Model directory not found: {options.ModelDirectory}");

        _tokenizer = new MarianTokenizer(options.ModelDirectory, useVocabInverseForDecode: true);
        _encoderSession = CreateSession(Path.Combine(options.ModelDirectory, "encoder.onnx"), options);
        _decoderSession = CreateSession(Path.Combine(options.ModelDirectory, "decoder.onnx"), options);

        (_kvPlanes, _attentionHeads, _headDim) = ResolveKvCacheDimensions(_decoderSession);
    }

    private static (int KvPlanes, int AttentionHeads, int HeadDim) ResolveKvCacheDimensions(InferenceSession decoderSession)
    {
        if (decoderSession.InputMetadata.TryGetValue("past_kv", out var meta) && meta.Dimensions.Length == 5)
        {
            int planes = meta.Dimensions[1] > 0 ? meta.Dimensions[1] : DefaultKvPlanes;
            int heads = meta.Dimensions[2] > 0 ? meta.Dimensions[2] : DefaultAttentionHeads;
            int headDim = meta.Dimensions[4] > 0 ? meta.Dimensions[4] : DefaultHeadDim;
            return (planes, heads, headDim);
        }

        return (DefaultKvPlanes, DefaultAttentionHeads, DefaultHeadDim);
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

        sessionOptions.AddSessionConfigEntry("session.intra_op.allow_spinning", "0");
        return new InferenceSession(modelPath, sessionOptions);
    }

    /// <inheritdoc />
    public TranslationResult Translate(
        string text,
        IReadOnlyList<GlossaryEntry>? glossary = null,
        TranslationRequestOptions? requestOptions = null)
    {
        var sw = Stopwatch.StartNew();

        var plan = TextChunker.BuildPlan(text, _tokenizer);
        var chunks = plan.Batches.SelectMany(static b => b).ToList();

        var (translatedChunks, _, totalOutputTokens) = TranslateChunksWithTokenCounts(chunks, glossary, requestOptions);

        var lines = new List<string>[plan.LineCount];
        for (int i = 0; i < lines.Length; i++)
            lines[i] = [];

        for (int i = 0; i < chunks.Count; i++)
            lines[chunks[i].LineIndex].Add(translatedChunks[i].Trim());

        string rawOutput = string.Join("\n", lines.Select(static parts => string.Join(" ", parts)));
        string finalOutput = _options.EnablePostProcessing
            ? TranslationPostProcessor.Clean(rawOutput, text)
            : rawOutput;

        sw.Stop();
        return new TranslationResult(finalOutput, chunks.Count, totalOutputTokens, sw.Elapsed.TotalMilliseconds);
    }

    /// <inheritdoc />
    public BatchTranslationResult TranslateChapters(
        IReadOnlyList<ChapterInput> chapters,
        IReadOnlyList<GlossaryEntry>? glossary = null,
        TranslationRequestOptions? requestOptions = null)
    {
        var sw = Stopwatch.StartNew();
        if (chapters.Count == 0)
            return new BatchTranslationResult([], 0, 0, 0);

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
                pooledChunks.Add(new SourceChunk(chapters[c].Title!, -1));
            }

            string source = chapters[c].Text;
            chapterSources[c] = source;
            var plan = TextChunker.BuildPlan(source, _tokenizer);
            chapterPlans[c] = plan;

            int start = pooledChunks.Count;
            foreach (var batch in plan.Batches)
                pooledChunks.AddRange(batch);

            chapterChunkRanges[c] = (start, pooledChunks.Count - start);
        }

        var (translatedAll, perChunkTokens, totalTokens) = TranslateChunksWithTokenCounts(
            pooledChunks,
            glossary,
            requestOptions);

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

    private (List<string> Outputs, int[] PerChunkTokens, int TotalTokens) TranslateChunksWithTokenCounts(
        List<SourceChunk> chunks,
        IReadOnlyList<GlossaryEntry>? glossary,
        TranslationRequestOptions? requestOptions)
    {
        var compiledGlossary = TextChunker.PrepareGlossary(glossary);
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
                    fallbackSubIndices.Add(subIndex);
                }
            }
        }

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

        var sortedOrder = OnnxMarianTranslator.OrderByLengthDescending(encodedUnique);

        int batchSize = Math.Max(1, requestOptions?.BatchSize ?? _options.BatchSize);
        int maxNewTokens = Math.Clamp(requestOptions?.MaxNewTokens ?? _options.MaxNewTokens, 1, 256);
        int numBeams = Math.Clamp(requestOptions?.NumBeams ?? _options.NumBeams, 1, 8);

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

        int effectiveMaxNewTokens = OnnxMarianTranslator.ComputeDynamicMaxNewTokens(maxSrcLen, maxNewTokens);
        int totalEncElems = batchSize * maxSrcLen;

        long[] encInputIds = ArrayPool<long>.Shared.Rent(totalEncElems);
        long[] encAttnMask = ArrayPool<long>.Shared.Rent(totalEncElems);

        try
        {
            encInputIds.AsSpan(0, totalEncElems).Fill(_tokenizer.PadTokenId);
            encAttnMask.AsSpan(0, totalEncElems).Clear();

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

            using var encInputVal = OrtValue.CreateTensorValueFromMemory(
                OrtMemoryInfo.DefaultInstance,
                encInputIds.AsMemory(0, totalEncElems),
                [batchSize, maxSrcLen]);
            using var encMaskVal = OrtValue.CreateTensorValueFromMemory(
                OrtMemoryInfo.DefaultInstance,
                encAttnMask.AsMemory(0, totalEncElems),
                [batchSize, maxSrcLen]);
            using var encOutputs = _encoderSession.Run(
                _runOptions,
                EncoderInputNames,
                [encInputVal, encMaskVal],
                EncoderOutputNames);

            int[][] generatedIds = DecodeIncremental(
                batchSize,
                numBeams,
                effectiveMaxNewTokens,
                encMaskVal,
                encOutputs[0]);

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
            ArrayPool<long>.Shared.Return(encInputIds);
            ArrayPool<long>.Shared.Return(encAttnMask);
        }
    }

    private int[][] DecodeIncremental(
        int batchSize,
        int numBeams,
        int maxNewTokens,
        OrtValue encMaskVal,
        OrtValue crossKvVal)
    {
        int vocabSize = _tokenizer.VocabSize;
        int eosId = _tokenizer.EosTokenId;
        int startTokenId = _tokenizer.DecoderStartTokenId;

        var active = new int[batchSize];
        var parent = new long[batchSize];
        var lastTokens = new long[batchSize];
        var scores = new float[batchSize];
        var histories = new List<int>[batchSize];
        var completed = new int[batchSize][];
        var bestScore = new float[batchSize];

        for (int b = 0; b < batchSize; b++)
        {
            active[b] = b;
            parent[b] = b;
            lastTokens[b] = startTokenId;
            scores[b] = 0f;
            histories[b] = [];
            bestScore[b] = float.NegativeInfinity;
        }

        int currentBeams = 1;
        using var emptyPastVal = OrtValue.CreateTensorValueFromMemory(
            OrtMemoryInfo.DefaultInstance,
            Memory<float>.Empty,
            [batchSize, _kvPlanes, _attentionHeads, 0, _headDim]);

        IDisposableReadOnlyCollection<OrtValue>? prevOutputs = null;
        OrtValue pastKvVal = emptyPastVal;

        try
        {
            for (int step = 0; step < maxNewTokens; step++)
            {
                int liveRows = active.Length * currentBeams;
                var sourceIndex = new long[liveRows];
                for (int i = 0; i < active.Length; i++)
                {
                    long srcIdx = active[i];
                    int rowBase = i * currentBeams;
                    for (int k = 0; k < currentBeams; k++)
                        sourceIndex[rowBase + k] = srcIdx;
                }

                IDisposableReadOnlyCollection<OrtValue> currentOutputs;
                using (var tokenVal = OrtValue.CreateTensorValueFromMemory(
                    OrtMemoryInfo.DefaultInstance,
                    lastTokens.AsMemory(0, liveRows),
                    [liveRows, 1]))
                using (var sourceVal = OrtValue.CreateTensorValueFromMemory(
                    OrtMemoryInfo.DefaultInstance,
                    sourceIndex.AsMemory(0, liveRows),
                    [liveRows]))
                using (var parentVal = OrtValue.CreateTensorValueFromMemory(
                    OrtMemoryInfo.DefaultInstance,
                    parent.AsMemory(0, liveRows),
                    [liveRows]))
                {
                    currentOutputs = _decoderSession.Run(
                        _runOptions,
                        DecoderInputNames,
                        [tokenVal, encMaskVal, crossKvVal, sourceVal, pastKvVal, parentVal],
                        DecoderOutputNames);
                }

                prevOutputs?.Dispose();
                prevOutputs = currentOutputs;
                pastKvVal = currentOutputs[1];

                var logitsSpan = currentOutputs[0].GetTensorDataAsSpan<float>();
                float[] logitsCopy = ArrayPool<float>.Shared.Rent(liveRows * vocabSize);

                try
                {
                    logitsSpan.CopyTo(logitsCopy.AsSpan(0, liveRows * vocabSize));

                    var (nextScores, nextOrigins, nextTokens) = SelectTopK(
                        logitsCopy.AsSpan(0, liveRows * vocabSize),
                        scores,
                        active.Length,
                        currentBeams,
                        vocabSize,
                        numBeams,
                        eosId,
                        suppressEos: step == 0);

                    bool isFinalStep = step == maxNewTokens - 1;
                    var nextActive = new List<int>(active.Length);
                    var nextParentList = new List<long>(active.Length * numBeams);
                    var nextTokenList = new List<long>(active.Length * numBeams);
                    var nextScoreList = new List<float>(active.Length * numBeams);
                    var nextHistories = new List<List<int>>(active.Length * numBeams);

                    for (int i = 0; i < active.Length; i++)
                    {
                        int batchIdx = active[i];
                        int rowBase = i * numBeams;

                        int firstEndedK = -1;
                        for (int k = 0; k < numBeams; k++)
                        {
                            if (nextTokens[rowBase + k] == eosId || isFinalStep)
                            {
                                firstEndedK = k;
                                break;
                            }
                        }

                        if (firstEndedK >= 0)
                        {
                            float normScore = nextScores[rowBase + firstEndedK] / (step + 1);
                            if (normScore > bestScore[batchIdx])
                            {
                                int origin = nextOrigins[rowBase + firstEndedK];
                                var seq = new int[histories[origin].Count + 1];
                                histories[origin].CopyTo(seq);
                                seq[^1] = nextTokens[rowBase + firstEndedK];
                                completed[batchIdx] = seq;
                                bestScore[batchIdx] = normScore;
                            }
                        }

                        bool topEnded = nextTokens[rowBase] == eosId || isFinalStep;
                        if (topEnded)
                            continue;

                        nextActive.Add(batchIdx);
                        for (int k = 0; k < numBeams; k++)
                        {
                            int tok = nextTokens[rowBase + k];
                            int origin = nextOrigins[rowBase + k];
                            float sc = tok == eosId ? float.NegativeInfinity : nextScores[rowBase + k];

                            nextParentList.Add(origin);
                            nextTokenList.Add(tok);
                            nextScoreList.Add(sc);

                            var newHistory = new List<int>(histories[origin].Count + 1);
                            newHistory.AddRange(histories[origin]);
                            newHistory.Add(tok);
                            nextHistories.Add(newHistory);
                        }
                    }

                    if (nextActive.Count == 0)
                        break;

                    active = [.. nextActive];
                    parent = [.. nextParentList];
                    lastTokens = [.. nextTokenList];
                    scores = [.. nextScoreList];
                    histories = [.. nextHistories];
                    currentBeams = numBeams;
                }
                finally
                {
                    ArrayPool<float>.Shared.Return(logitsCopy);
                }
            }
        }
        finally
        {
            prevOutputs?.Dispose();
        }

        for (int b = 0; b < batchSize; b++)
            completed[b] ??= [eosId];

        return completed;
    }

    /// <summary>
    /// Applies per-row log-softmax (optionally suppressing EOS on step 0), adds cumulative beam scores,
    /// and selects the top <paramref name="width"/> continuations per active source item.
    /// </summary>
    internal static (float[] Scores, int[] Origins, int[] Tokens) SelectTopK(
        Span<float> logits,
        ReadOnlySpan<float> prevScores,
        int activeCount,
        int currentBeams,
        int vocabSize,
        int width,
        int eosTokenId,
        bool suppressEos)
    {
        for (int i = 0; i < activeCount; i++)
        {
            for (int k = 0; k < currentBeams; k++)
            {
                int rowIndex = i * currentBeams + k;
                Span<float> row = logits.Slice(rowIndex * vocabSize, vocabSize);

                float maxVal = float.NegativeInfinity;
                for (int v = 0; v < vocabSize; v++)
                {
                    if (row[v] > maxVal)
                        maxVal = row[v];
                }

                double expSum = 0.0;
                for (int v = 0; v < vocabSize; v++)
                    expSum += Math.Exp(row[v] - maxVal);

                float logZ = maxVal + (float)Math.Log(expSum);
                float prev = prevScores[rowIndex];
                for (int v = 0; v < vocabSize; v++)
                    row[v] = (row[v] - logZ) + prev;

                if (suppressEos && (uint)eosTokenId < (uint)vocabSize)
                    row[eosTokenId] = float.NegativeInfinity;
            }
        }

        int totalOut = activeCount * width;
        var outScores = new float[totalOut];
        var outOrigins = new int[totalOut];
        var outTokens = new int[totalOut];
        int groupLen = currentBeams * vocabSize;

        for (int i = 0; i < activeCount; i++)
        {
            Span<float> group = logits.Slice(i * groupLen, groupLen);
            int rowBase = i * currentBeams;
            int outBase = i * width;

            for (int rank = 0; rank < width; rank++)
            {
                int bestIdx = 0;
                float bestVal = group[0];
                for (int j = 1; j < groupLen; j++)
                {
                    if (group[j] > bestVal)
                    {
                        bestVal = group[j];
                        bestIdx = j;
                    }
                }

                outScores[outBase + rank] = bestVal;
                outOrigins[outBase + rank] = rowBase + (bestIdx / vocabSize);
                outTokens[outBase + rank] = bestIdx % vocabSize;
                group[bestIdx] = float.NegativeInfinity;
            }
        }

        return (outScores, outOrigins, outTokens);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _runOptions.Dispose();
        _encoderSession.Dispose();
        _decoderSession.Dispose();
    }
}
