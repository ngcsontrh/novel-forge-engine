using System.Numerics;
using System.Numerics.Tensors;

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
        if (values.IsEmpty)
            throw new ArgumentException("Span must not be empty.", nameof(values));

        return TensorPrimitives.IndexOfMax(values);
    }

    /// <summary>
    /// Computes numerically stable <c>log(sum(exp(logits)))</c> using SIMD primitives and
    /// <paramref name="scratch"/> as temporary storage.
    /// </summary>
    public static float LogSumExp(ReadOnlySpan<float> logits, Span<float> scratch)
    {
        float max = TensorPrimitives.Max(logits);
        TensorPrimitives.Subtract(logits, max, scratch);
        TensorPrimitives.Exp(scratch, scratch);
        float sumExp = TensorPrimitives.Sum(scratch);
        return max + MathF.Log(sumExp);
    }

    /// <summary>
    /// Computes numerically stable log-softmax probabilities from raw logits into <paramref name="output"/>.
    /// </summary>
    public static void LogSoftmax(ReadOnlySpan<float> logits, Span<float> output)
    {
        float logSumExp = LogSumExp(logits, output);
        TensorPrimitives.Subtract(logits, logSumExp, output);
    }

    /// <summary>
    /// Selects the top <paramref name="destination"/>.Length highest-scoring elements in descending order
    /// without allocating.
    /// </summary>
    public static void TopK(ReadOnlySpan<float> values, Span<(int Index, float Value)> destination)
    {
        if (destination.IsEmpty)
            return;

        destination.Fill((-1, float.NegativeInfinity));

        float minVal = float.NegativeInfinity;
        int minPos = 0;
        int i = 0;

        if (Vector.IsHardwareAccelerated && values.Length >= Vector<float>.Count * 4)
        {
            int vecLen = Vector<float>.Count;
            var minVec = new Vector<float>(minVal);

            for (; i <= values.Length - vecLen; i += vecLen)
            {
                var v = new Vector<float>(values.Slice(i, vecLen));
                if (!Vector.GreaterThanAny(v, minVec))
                    continue;

                for (int lane = 0; lane < vecLen; lane++)
                {
                    float val = values[i + lane];
                    if (val <= minVal)
                        continue;

                    destination[minPos] = (i + lane, val);
                    FindMin(destination, out minVal, out minPos);
                    minVec = new Vector<float>(minVal);
                }
            }
        }

        for (; i < values.Length; i++)
        {
            float val = values[i];
            if (val <= minVal)
                continue;

            destination[minPos] = (i, val);
            FindMin(destination, out minVal, out minPos);
        }

        // Insertion sort descending by Value (stable for ties, zero delegate allocations).
        for (int a = 1; a < destination.Length; a++)
        {
            var key = destination[a];
            int b = a - 1;
            while (b >= 0 && destination[b].Value < key.Value)
            {
                destination[b + 1] = destination[b];
                b--;
            }
            destination[b + 1] = key;
        }
    }

    /// <summary>
    /// Selects the top <paramref name="k"/> highest-scoring elements in descending order.
    /// </summary>
    public static (int Index, float Value)[] TopK(ReadOnlySpan<float> values, int k)
    {
        var top = new (int Index, float Value)[k];
        TopK(values, top);
        return top;
    }

    /// <summary>
    /// Copies batch rows selected by <paramref name="selectedIndices"/> from <paramref name="source"/>
    /// into <paramref name="destination"/>, supporting reordering, shrinking, and expansion.
    /// </summary>
    public static void GatherBatchRows<T>(
        ReadOnlySpan<T> source,
        int sourceBatchCount,
        ReadOnlySpan<int> selectedIndices,
        Span<T> destination)
    {
        int rowStride = source.Length / sourceBatchCount;
        for (int i = 0; i < selectedIndices.Length; i++)
        {
            source.Slice(selectedIndices[i] * rowStride, rowStride)
                .CopyTo(destination.Slice(i * rowStride, rowStride));
        }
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
        var dest = new float[source.Length];
        GatherBatchRows<float>(source, batchCount, parentIndices, dest);
        return dest;
    }

    private static void FindMin(ReadOnlySpan<(int Index, float Value)> items, out float minVal, out int minPos)
    {
        minVal = items[0].Value;
        minPos = 0;
        for (int j = 1; j < items.Length; j++)
        {
            if (items[j].Value < minVal)
            {
                minVal = items[j].Value;
                minPos = j;
            }
        }
    }
}
