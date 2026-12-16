namespace NovelForgeEngine.AI;

/// <summary>
/// Low-level tensor and probability math helpers used during greedy and beam search decoding.
/// </summary>
internal static class TensorMath
{
    /// <summary>
    /// Returns the index of the maximum element in <paramref name="values"/>.
    /// </summary>
    public static int ArgMax(ReadOnlySpan<float> values)
    {
        int bestIdx = 0;
        float bestVal = values[0];
        for (int i = 1; i < values.Length; i++)
        {
            if (values[i] > bestVal)
            {
                bestVal = values[i];
                bestIdx = i;
            }
        }
        return bestIdx;
    }

    /// <summary>
    /// Computes numerically stable log-softmax probabilities from raw logits into <paramref name="output"/>.
    /// </summary>
    public static void LogSoftmax(ReadOnlySpan<float> logits, float[] output)
    {
        float max = float.NegativeInfinity;
        for (int i = 0; i < logits.Length; i++)
        {
            if (logits[i] > max) max = logits[i];
        }

        double sumExp = 0;
        for (int i = 0; i < logits.Length; i++)
            sumExp += Math.Exp(logits[i] - max);

        float logSumExp = max + (float)Math.Log(sumExp);
        for (int i = 0; i < logits.Length; i++)
            output[i] = logits[i] - logSumExp;
    }

    /// <summary>
    /// Selects the top <paramref name="k"/> highest-scoring elements in descending order.
    /// </summary>
    public static (int Index, float Value)[] TopK(float[] values, int k)
    {
        var top = new (int Index, float Value)[k];
        for (int i = 0; i < k; i++)
            top[i] = (-1, float.NegativeInfinity);

        float minVal = float.NegativeInfinity;
        int minPos = 0;

        for (int i = 0; i < values.Length; i++)
        {
            float v = values[i];
            if (v <= minVal)
                continue;

            top[minPos] = (i, v);
            minVal = top[0].Value;
            minPos = 0;
            for (int j = 1; j < k; j++)
            {
                if (top[j].Value < minVal)
                {
                    minVal = top[j].Value;
                    minPos = j;
                }
            }
        }

        Array.Sort(top, (a, b) => b.Value.CompareTo(a.Value));
        return top;
    }

    /// <summary>
    /// Repeats each batch row <paramref name="repeats"/> consecutive times (expanding <c>[B, ...]</c> to <c>[B * K, ...]</c>).
    /// </summary>
    public static T[] RepeatInterleave<T>(T[] source, int batchSize, int repeats)
    {
        int rowStride = source.Length / batchSize;
        var dest = new T[source.Length * repeats];
        for (int b = 0; b < batchSize; b++)
        {
            int srcOffset = b * rowStride;
            for (int r = 0; r < repeats; r++)
            {
                int dstOffset = (b * repeats + r) * rowStride;
                Array.Copy(source, srcOffset, dest, dstOffset, rowStride);
            }
        }
        return dest;
    }

    /// <summary>
    /// Reorders KV-cache batch rows according to selected parent beam indices.
    /// </summary>
    public static float[] ReorderBatchRows(float[] source, int batchCount, int[] parentIndices)
    {
        int rowStride = source.Length / batchCount;
        var dest = new float[source.Length];
        for (int i = 0; i < batchCount; i++)
        {
            Array.Copy(source, parentIndices[i] * rowStride, dest, i * rowStride, rowStride);
        }
        return dest;
    }
}
