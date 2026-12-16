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
    private readonly TranslationOptions _options;
    private readonly MarianTokenizer _tokenizer;
    private readonly Opencc? _opencc;
    private readonly Lock _openccLock = new();
    private readonly InferenceSession _encoderSession;
    private readonly InferenceSession _decoderSession;
    private readonly InferenceSession _decoderWithPastSession;
    private readonly RunOptions _runOptions = new();
    private readonly int _decoderLayers;

    /// <summary>
    /// Gets the name of the active ONNX Runtime execution provider.
    /// </summary>
    public string ExecutionProvider { get; }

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

        ExecutionProvider = "CPUExecutionProvider";

        _encoderSession = CreateSession(Path.Combine(options.ModelDirectory, "encoder_model.onnx"), options);
        _decoderSession = CreateSession(Path.Combine(options.ModelDirectory, "decoder_model.onnx"), options);
        _decoderWithPastSession = CreateSession(Path.Combine(options.ModelDirectory, "decoder_with_past_model.onnx"), options);

        _decoderLayers = _decoderWithPastSession.InputMetadata.Keys
            .Count(k => k.EndsWith(".decoder.key", StringComparison.Ordinal));
    }

    private static InferenceSession CreateSession(string modelPath, TranslationOptions options)
    {
        using var sessionOptions = new SessionOptions
        {
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR,
        };

        if (options.IntraOpNumThreads > 0)
            sessionOptions.IntraOpNumThreads = options.IntraOpNumThreads;

        return new InferenceSession(modelPath, sessionOptions);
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
        var chunks = plan.Batches.SelectMany(b => b).ToList();

        var (translatedChunks, totalOutputTokens) = TranslateChunks(chunks, glossary, requestOptions);

        var lines = new List<string>[plan.LineCount];
        for (int i = 0; i < lines.Length; i++)
            lines[i] = [];

        for (int i = 0; i < chunks.Count; i++)
            lines[chunks[i].LineIndex].Add(translatedChunks[i].Trim());

        string rawOutput = string.Join("\n", lines.Select(parts => string.Join(" ", parts)));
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

            string rawOutput = string.Join("\n", lines.Select(parts => string.Join(" ", parts)));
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

    private (List<string> Outputs, int[] PerChunkTokens, int TotalTokens) TranslateChunksWithTokenCounts(
        List<SourceChunk> chunks,
        IReadOnlyList<GlossaryEntry>? glossary,
        TranslationRequestOptions? requestOptions)
    {
        var chunkPieces = new List<List<(string? Text, bool IsGlossary)>>(chunks.Count);
        var requests = new List<(int ChunkIndex, int PieceIndex, string Text)>();
        var perChunkTokens = new int[chunks.Count];

        for (int chunkIndex = 0; chunkIndex < chunks.Count; chunkIndex++)
        {
            var pieces = new List<(string? Text, bool IsGlossary)>();
            foreach (var (part, replacement) in TextChunker.SplitByGlossary(chunks[chunkIndex].Text, glossary))
            {
                if (replacement is not null)
                {
                    pieces.Add((replacement, true));
                }
                else
                {
                    pieces.Add((null, false));
                    requests.Add((chunkIndex, pieces.Count - 1, part));
                }
            }
            chunkPieces.Add(pieces);
        }

        int totalOutputTokens = 0;
        int batchSize = Math.Max(1, requestOptions?.BatchSize ?? _options.BatchSize);
        int maxNewTokens = Math.Clamp(requestOptions?.MaxNewTokens ?? _options.MaxNewTokens, 1, 1024);
        int numBeams = Math.Clamp(requestOptions?.NumBeams ?? _options.NumBeams, 1, 16);

        for (int start = 0; start < requests.Count; start += batchSize)
        {
            int count = Math.Min(batchSize, requests.Count - start);
            var batchTexts = new string[count];
            for (int i = 0; i < count; i++)
                batchTexts[i] = requests[start + i].Text;

            var (batchOutputs, batchTokenCounts) = GenerateBatch(batchTexts, maxNewTokens, numBeams);

            for (int i = 0; i < count; i++)
            {
                var (chunkIndex, pieceIndex, _) = requests[start + i];
                chunkPieces[chunkIndex][pieceIndex] = (batchOutputs[i], false);
                perChunkTokens[chunkIndex] += batchTokenCounts[i];
                totalOutputTokens += batchTokenCounts[i];
            }
        }

        var results = new List<string>(chunks.Count);
        foreach (var pieces in chunkPieces)
        {
            var normalized = pieces.Select(p => (p.Text ?? string.Empty, p.IsGlossary)).ToList();
            results.Add(TextChunker.JoinTranslatedParts(normalized));
        }

        return (results, perChunkTokens, totalOutputTokens);
    }

    private (string[] Outputs, int[] TokenCounts) GenerateBatch(string[] texts, int maxNewTokens, int numBeams)
    {
        if (texts.Length == 0)
            return ([], []);

        int batchSize = texts.Length;
        var encodedList = new int[batchSize][];
        int maxSrcLen = 0;
        for (int b = 0; b < batchSize; b++)
        {
            encodedList[b] = _tokenizer.Encode(texts[b], addSpecialTokens: true);
            if (encodedList[b].Length > maxSrcLen)
                maxSrcLen = encodedList[b].Length;
        }

        // Pad encoder inputs
        var encInputIds = new long[batchSize * maxSrcLen];
        var encAttnMask = new long[batchSize * maxSrcLen];
        Array.Fill(encInputIds, (long)_tokenizer.PadTokenId);
        for (int b = 0; b < batchSize; b++)
        {
            var ids = encodedList[b];
            for (int i = 0; i < ids.Length; i++)
            {
                encInputIds[b * maxSrcLen + i] = ids[i];
                encAttnMask[b * maxSrcLen + i] = 1;
            }
        }

        // 1. Run encoder
        float[] encoderHidden;
        long[] encoderHiddenShape;
        using (var encInputVal = OrtValue.CreateTensorValueFromMemory(encInputIds, [batchSize, maxSrcLen]))
        using (var encMaskVal = OrtValue.CreateTensorValueFromMemory(encAttnMask, [batchSize, maxSrcLen]))
        {
            var encInputs = new Dictionary<string, OrtValue>
            {
                ["input_ids"] = encInputVal,
                ["attention_mask"] = encMaskVal,
            };
            using var encOutputs = _encoderSession.Run(_runOptions, encInputs, _encoderSession.OutputNames);
            var hiddenTensor = encOutputs[0];
            encoderHiddenShape = hiddenTensor.GetTensorTypeAndShape().Shape;
            encoderHidden = hiddenTensor.GetTensorDataAsSpan<float>().ToArray();
        }

        int[][] generatedIds = numBeams == 1
            ? RunGreedyDecode(batchSize, maxSrcLen, maxNewTokens, encAttnMask, encoderHidden, encoderHiddenShape)
            : RunBeamSearchDecode(batchSize, numBeams, maxSrcLen, maxNewTokens, encAttnMask, encoderHidden, encoderHiddenShape);

        var decoded = new string[batchSize];
        var tokenCounts = new int[batchSize];
        for (int b = 0; b < batchSize; b++)
        {
            tokenCounts[b] = generatedIds[b].Length;
            decoded[b] = _tokenizer.Decode(generatedIds[b], skipSpecialTokens: true);
        }

        return (decoded, tokenCounts);
    }

    private int[][] RunGreedyDecode(
        int batchSize,
        int maxSrcLen,
        int maxNewTokens,
        long[] encAttnMask,
        float[] encoderHidden,
        long[] encoderHiddenShape)
    {
        int vocabSize = _tokenizer.VocabSize;
        int eosId = _tokenizer.EosTokenId;
        int padId = _tokenizer.PadTokenId;

        var sequences = new List<int>[batchSize];
        var finished = new bool[batchSize];
        for (int b = 0; b < batchSize; b++)
            sequences[b] = new List<int>(64);

        var decInputIds = new long[batchSize];
        Array.Fill(decInputIds, (long)_tokenizer.DecoderStartTokenId);

        // Step 0: decoder_model.onnx
        float[] logits;
        var encKeys = new float[_decoderLayers][];
        var encVals = new float[_decoderLayers][];
        var decKeys = new float[_decoderLayers][];
        var decVals = new float[_decoderLayers][];
        long[] encKvShape = [];
        long[] decKvShape = [];

        using (var maskVal = OrtValue.CreateTensorValueFromMemory(encAttnMask, [batchSize, maxSrcLen]))
        using (var decIdVal = OrtValue.CreateTensorValueFromMemory(decInputIds, [batchSize, 1]))
        using (var encHidVal = OrtValue.CreateTensorValueFromMemory(encoderHidden, encoderHiddenShape))
        {
            var inputs = new Dictionary<string, OrtValue>
            {
                ["encoder_attention_mask"] = maskVal,
                ["input_ids"] = decIdVal,
                ["encoder_hidden_states"] = encHidVal,
            };
            using var outputs = _decoderSession.Run(_runOptions, inputs, _decoderSession.OutputNames);
            logits = outputs[0].GetTensorDataAsSpan<float>().ToArray();

            for (int l = 0; l < _decoderLayers; l++)
            {
                int baseIdx = 1 + l * 4;
                decKvShape = outputs[baseIdx].GetTensorTypeAndShape().Shape;
                encKvShape = outputs[baseIdx + 2].GetTensorTypeAndShape().Shape;
                decKeys[l] = outputs[baseIdx].GetTensorDataAsSpan<float>().ToArray();
                decVals[l] = outputs[baseIdx + 1].GetTensorDataAsSpan<float>().ToArray();
                encKeys[l] = outputs[baseIdx + 2].GetTensorDataAsSpan<float>().ToArray();
                encVals[l] = outputs[baseIdx + 3].GetTensorDataAsSpan<float>().ToArray();
            }
        }

        var staticInputs = new List<OrtValue>();
        var maskOrt = OrtValue.CreateTensorValueFromMemory(encAttnMask, [batchSize, maxSrcLen]);
        staticInputs.Add(maskOrt);

        var encKeyOrts = new OrtValue[_decoderLayers];
        var encValOrts = new OrtValue[_decoderLayers];
        for (int l = 0; l < _decoderLayers; l++)
        {
            encKeyOrts[l] = OrtValue.CreateTensorValueFromMemory(encKeys[l], encKvShape);
            encValOrts[l] = OrtValue.CreateTensorValueFromMemory(encVals[l], encKvShape);
            staticInputs.Add(encKeyOrts[l]);
            staticInputs.Add(encValOrts[l]);
        }

        try
        {
            for (int step = 0; step < maxNewTokens; step++)
            {
                bool allFinished = true;
                for (int b = 0; b < batchSize; b++)
                {
                    if (finished[b])
                    {
                        decInputIds[b] = padId;
                        continue;
                    }

                    int nextToken = (step == maxNewTokens - 1 && _tokenizer.ForcedEosTokenId.HasValue)
                        ? _tokenizer.ForcedEosTokenId.Value
                        : TensorMath.ArgMax(logits.AsSpan(b * vocabSize, vocabSize));

                    sequences[b].Add(nextToken);
                    decInputIds[b] = nextToken;
                    if (nextToken == eosId)
                        finished[b] = true;
                    else
                        allFinished = false;
                }

                if (allFinished || step == maxNewTokens - 1)
                    break;

                var stepInputs = new Dictionary<string, OrtValue>
                {
                    ["encoder_attention_mask"] = maskOrt,
                };
                var tempOrts = new List<OrtValue>();
                try
                {
                    var idOrt = OrtValue.CreateTensorValueFromMemory(decInputIds, [batchSize, 1]);
                    tempOrts.Add(idOrt);
                    stepInputs["input_ids"] = idOrt;

                    for (int l = 0; l < _decoderLayers; l++)
                    {
                        var dkOrt = OrtValue.CreateTensorValueFromMemory(decKeys[l], decKvShape);
                        var dvOrt = OrtValue.CreateTensorValueFromMemory(decVals[l], decKvShape);
                        tempOrts.Add(dkOrt);
                        tempOrts.Add(dvOrt);

                        stepInputs[$"past_key_values.{l}.decoder.key"] = dkOrt;
                        stepInputs[$"past_key_values.{l}.decoder.value"] = dvOrt;
                        stepInputs[$"past_key_values.{l}.encoder.key"] = encKeyOrts[l];
                        stepInputs[$"past_key_values.{l}.encoder.value"] = encValOrts[l];
                    }

                    using var outputs = _decoderWithPastSession.Run(_runOptions, stepInputs, _decoderWithPastSession.OutputNames);
                    logits = outputs[0].GetTensorDataAsSpan<float>().ToArray();
                    for (int l = 0; l < _decoderLayers; l++)
                    {
                        int baseIdx = 1 + l * 2;
                        decKvShape = outputs[baseIdx].GetTensorTypeAndShape().Shape;
                        decKeys[l] = outputs[baseIdx].GetTensorDataAsSpan<float>().ToArray();
                        decVals[l] = outputs[baseIdx + 1].GetTensorDataAsSpan<float>().ToArray();
                    }
                }
                finally
                {
                    foreach (var o in tempOrts) o.Dispose();
                }
            }
        }
        finally
        {
            foreach (var o in staticInputs) o.Dispose();
        }

        return sequences.Select(s => s.ToArray()).ToArray();
    }

    private int[][] RunBeamSearchDecode(
        int batchSize,
        int numBeams,
        int maxSrcLen,
        int maxNewTokens,
        long[] encAttnMask,
        float[] encoderHidden,
        long[] encoderHiddenShape)
    {
        int vocabSize = _tokenizer.VocabSize;
        int eosId = _tokenizer.EosTokenId;
        int padId = _tokenizer.PadTokenId;
        float lengthPenalty = _options.LengthPenalty;
        int batchBeams = batchSize * numBeams;

        var step0Ids = new long[batchSize];
        Array.Fill(step0Ids, (long)_tokenizer.DecoderStartTokenId);

        float[] step0Logits;
        var encKeys0 = new float[_decoderLayers][];
        var encVals0 = new float[_decoderLayers][];
        var decKeys0 = new float[_decoderLayers][];
        var decVals0 = new float[_decoderLayers][];
        long[] encKvShape0 = [];
        long[] decKvShape0 = [];

        using (var maskVal = OrtValue.CreateTensorValueFromMemory(encAttnMask, [batchSize, maxSrcLen]))
        using (var decIdVal = OrtValue.CreateTensorValueFromMemory(step0Ids, [batchSize, 1]))
        using (var encHidVal = OrtValue.CreateTensorValueFromMemory(encoderHidden, encoderHiddenShape))
        {
            var inputs = new Dictionary<string, OrtValue>
            {
                ["encoder_attention_mask"] = maskVal,
                ["input_ids"] = decIdVal,
                ["encoder_hidden_states"] = encHidVal,
            };
            using var outputs = _decoderSession.Run(_runOptions, inputs, _decoderSession.OutputNames);
            step0Logits = outputs[0].GetTensorDataAsSpan<float>().ToArray();

            for (int l = 0; l < _decoderLayers; l++)
            {
                int baseIdx = 1 + l * 4;
                decKvShape0 = outputs[baseIdx].GetTensorTypeAndShape().Shape;
                encKvShape0 = outputs[baseIdx + 2].GetTensorTypeAndShape().Shape;
                decKeys0[l] = outputs[baseIdx].GetTensorDataAsSpan<float>().ToArray();
                decVals0[l] = outputs[baseIdx + 1].GetTensorDataAsSpan<float>().ToArray();
                encKeys0[l] = outputs[baseIdx + 2].GetTensorDataAsSpan<float>().ToArray();
                encVals0[l] = outputs[baseIdx + 3].GetTensorDataAsSpan<float>().ToArray();
            }
        }

        var beamScores = new float[batchBeams];
        var beamTokens = new List<int>[batchBeams];
        var hypotheses = new BeamHypotheses[batchSize];
        var batchDone = new bool[batchSize];
        for (int b = 0; b < batchSize; b++)
            hypotheses[b] = new BeamHypotheses(numBeams, lengthPenalty);

        var nextInputIds = new long[batchBeams];
        var logProbsBuf = new float[vocabSize];

        int topKCount = 2 * numBeams;
        for (int b = 0; b < batchSize; b++)
        {
            TensorMath.LogSoftmax(step0Logits.AsSpan(b * vocabSize, vocabSize), logProbsBuf);
            var topCandidates = TensorMath.TopK(logProbsBuf, topKCount);

            int beamIdx = 0;
            foreach (var (tokenId, score) in topCandidates)
            {
                if (tokenId == eosId)
                {
                    if (beamIdx < numBeams)
                        hypotheses[b].Add([eosId], score);
                    continue;
                }

                int row = b * numBeams + beamIdx;
                beamScores[row] = score;
                beamTokens[row] = [tokenId];
                nextInputIds[row] = tokenId;
                beamIdx++;
                if (beamIdx == numBeams)
                    break;
            }

            while (beamIdx < numBeams)
            {
                int row = b * numBeams + beamIdx;
                beamScores[row] = -1e9f;
                beamTokens[row] = [padId];
                nextInputIds[row] = padId;
                beamIdx++;
            }

            if (hypotheses[b].IsDone(beamScores[b * numBeams], curLen: 2))
                batchDone[b] = true;
        }

        var expandedMask = TensorMath.RepeatInterleave(encAttnMask, batchSize, numBeams);
        long[] expandedEncKvShape = [batchBeams, encKvShape0[1], encKvShape0[2], encKvShape0[3]];
        long[] decKvShape = [batchBeams, decKvShape0[1], decKvShape0[2], decKvShape0[3]];

        var decKeys = new float[_decoderLayers][];
        var decVals = new float[_decoderLayers][];
        var encKeyOrts = new OrtValue[_decoderLayers];
        var encValOrts = new OrtValue[_decoderLayers];
        var staticInputs = new List<OrtValue>();

        var maskOrt = OrtValue.CreateTensorValueFromMemory(expandedMask, [batchBeams, maxSrcLen]);
        staticInputs.Add(maskOrt);

        for (int l = 0; l < _decoderLayers; l++)
        {
            decKeys[l] = TensorMath.RepeatInterleave(decKeys0[l], batchSize, numBeams);
            decVals[l] = TensorMath.RepeatInterleave(decVals0[l], batchSize, numBeams);
            var ek = TensorMath.RepeatInterleave(encKeys0[l], batchSize, numBeams);
            var ev = TensorMath.RepeatInterleave(encVals0[l], batchSize, numBeams);
            encKeyOrts[l] = OrtValue.CreateTensorValueFromMemory(ek, expandedEncKvShape);
            encValOrts[l] = OrtValue.CreateTensorValueFromMemory(ev, expandedEncKvShape);
            staticInputs.Add(encKeyOrts[l]);
            staticInputs.Add(encValOrts[l]);
        }

        var parentBeamIndices = new int[batchBeams];

        try
        {
            for (int step = 1; step < maxNewTokens; step++)
            {
                if (batchDone.All(d => d))
                    break;

                float[] stepLogits;
                var newDecKeys = new float[_decoderLayers][];
                var newDecVals = new float[_decoderLayers][];
                long[] newDecKvShape = decKvShape;

                var stepInputs = new Dictionary<string, OrtValue>
                {
                    ["encoder_attention_mask"] = maskOrt,
                };
                var tempOrts = new List<OrtValue>();
                try
                {
                    var idOrt = OrtValue.CreateTensorValueFromMemory(nextInputIds, [batchBeams, 1]);
                    tempOrts.Add(idOrt);
                    stepInputs["input_ids"] = idOrt;

                    for (int l = 0; l < _decoderLayers; l++)
                    {
                        var dkOrt = OrtValue.CreateTensorValueFromMemory(decKeys[l], decKvShape);
                        var dvOrt = OrtValue.CreateTensorValueFromMemory(decVals[l], decKvShape);
                        tempOrts.Add(dkOrt);
                        tempOrts.Add(dvOrt);

                        stepInputs[$"past_key_values.{l}.decoder.key"] = dkOrt;
                        stepInputs[$"past_key_values.{l}.decoder.value"] = dvOrt;
                        stepInputs[$"past_key_values.{l}.encoder.key"] = encKeyOrts[l];
                        stepInputs[$"past_key_values.{l}.encoder.value"] = encValOrts[l];
                    }

                    using var outputs = _decoderWithPastSession.Run(_runOptions, stepInputs, _decoderWithPastSession.OutputNames);
                    stepLogits = outputs[0].GetTensorDataAsSpan<float>().ToArray();
                    for (int l = 0; l < _decoderLayers; l++)
                    {
                        int baseIdx = 1 + l * 2;
                        newDecKvShape = outputs[baseIdx].GetTensorTypeAndShape().Shape;
                        newDecKeys[l] = outputs[baseIdx].GetTensorDataAsSpan<float>().ToArray();
                        newDecVals[l] = outputs[baseIdx + 1].GetTensorDataAsSpan<float>().ToArray();
                    }
                }
                finally
                {
                    foreach (var o in tempOrts) o.Dispose();
                }

                var nextBeamTokens = new List<int>[batchBeams];
                var nextBeamScores = new float[batchBeams];
                bool isLastStep = step == maxNewTokens - 1;

                for (int b = 0; b < batchSize; b++)
                {
                    if (batchDone[b])
                    {
                        for (int k = 0; k < numBeams; k++)
                        {
                            int row = b * numBeams + k;
                            parentBeamIndices[row] = row;
                            nextBeamTokens[row] = beamTokens[row];
                            nextBeamScores[row] = beamScores[row];
                            nextInputIds[row] = padId;
                        }
                        continue;
                    }

                    var candidates = new List<(int BeamOffset, int TokenId, float Score)>(numBeams * topKCount);
                    for (int k = 0; k < numBeams; k++)
                    {
                        int row = b * numBeams + k;
                        TensorMath.LogSoftmax(stepLogits.AsSpan(row * vocabSize, vocabSize), logProbsBuf);

                        if (isLastStep && _tokenizer.ForcedEosTokenId.HasValue)
                        {
                            int forcedId = _tokenizer.ForcedEosTokenId.Value;
                            candidates.Add((k, forcedId, beamScores[row] + logProbsBuf[forcedId]));
                        }
                        else
                        {
                            var beamTop = TensorMath.TopK(logProbsBuf, topKCount);
                            foreach (var (tok, lp) in beamTop)
                                candidates.Add((k, tok, beamScores[row] + lp));
                        }
                    }

                    candidates.Sort((a, c) => c.Score.CompareTo(a.Score));

                    int nextIdx = 0;
                    int seenCount = 0;
                    foreach (var (beamOffset, tokenId, score) in candidates)
                    {
                        int parentRow = b * numBeams + beamOffset;
                        if (tokenId == eosId)
                        {
                            if (seenCount < numBeams)
                            {
                                var finishedSeq = new int[beamTokens[parentRow].Count + 1];
                                beamTokens[parentRow].CopyTo(finishedSeq);
                                finishedSeq[^1] = eosId;
                                hypotheses[b].Add(finishedSeq, score);
                            }
                            seenCount++;
                            continue;
                        }

                        int outRow = b * numBeams + nextIdx;
                        parentBeamIndices[outRow] = parentRow;
                        var seq = new List<int>(beamTokens[parentRow].Count + 1);
                        seq.AddRange(beamTokens[parentRow]);
                        seq.Add(tokenId);
                        nextBeamTokens[outRow] = seq;
                        nextBeamScores[outRow] = score;
                        nextInputIds[outRow] = tokenId;

                        nextIdx++;
                        seenCount++;
                        if (nextIdx == numBeams)
                            break;
                    }

                    while (nextIdx < numBeams)
                    {
                        int outRow = b * numBeams + nextIdx;
                        parentBeamIndices[outRow] = b * numBeams;
                        nextBeamTokens[outRow] = beamTokens[b * numBeams];
                        nextBeamScores[outRow] = -1e9f;
                        nextInputIds[outRow] = padId;
                        nextIdx++;
                    }

                    if (hypotheses[b].IsDone(nextBeamScores[b * numBeams], curLen: step + 2))
                        batchDone[b] = true;
                }

                beamTokens = nextBeamTokens;
                beamScores = nextBeamScores;
                decKvShape = newDecKvShape;

                for (int l = 0; l < _decoderLayers; l++)
                {
                    decKeys[l] = TensorMath.ReorderBatchRows(newDecKeys[l], batchBeams, parentBeamIndices);
                    decVals[l] = TensorMath.ReorderBatchRows(newDecVals[l], batchBeams, parentBeamIndices);
                }
            }
        }
        finally
        {
            foreach (var o in staticInputs) o.Dispose();
        }

        var results = new int[batchSize][];
        for (int b = 0; b < batchSize; b++)
        {
            if (!batchDone[b])
            {
                for (int k = 0; k < numBeams; k++)
                {
                    int row = b * numBeams + k;
                    hypotheses[b].Add(beamTokens[row].ToArray(), beamScores[row]);
                }
            }
            results[b] = hypotheses[b].BestSequence();
        }

        return results;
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
