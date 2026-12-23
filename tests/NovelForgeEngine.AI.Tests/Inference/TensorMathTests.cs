namespace NovelForgeEngine.AI.Tests.Inference;

public sealed class TensorMathTests
{
    [Fact]
    public void ArgMax_ReturnsIndexOfLargestValue()
    {
        float[] values = [-5.2f, -1.1f, -3.4f, -1.05f, -9.0f];

        int idx = TensorMath.ArgMax(values);

        Assert.Equal(3, idx);
    }

    [Fact]
    public void LogSoftmax_IsNumericallyStableAndNormalized()
    {
        float[] logits = [1000f, 1001f, 1002f];
        var output = new float[logits.Length];

        TensorMath.LogSoftmax(logits, output);

        double probSum = output.Sum(x => Math.Exp(x));
        Assert.InRange(probSum, 0.9999, 1.0001);
        Assert.True(output[2] > output[1] && output[1] > output[0]);
        Assert.All(output, v => Assert.True(float.IsFinite(v) && v <= 0f));
    }

    [Fact]
    public void TopK_ReturnsTopKElementsInDescendingOrder()
    {
        float[] values = [0.2f, -1.5f, 4.7f, 2.1f, 4.7f, 0.0f];

        var top = TensorMath.TopK(values, 3);

        Assert.Equal(3, top.Length);
        Assert.Equal(4.7f, top[0].Value);
        Assert.Equal(4.7f, top[1].Value);
        Assert.Equal(2.1f, top[2].Value);
        Assert.Equal(3, top[2].Index);
    }

    [Fact]
    public void RepeatInterleave_RepeatsEachBatchRowConsecutively()
    {
        long[] source = [1, 2, 3, 4, 5, 6]; // batchSize=2, rowStride=3

        var expanded = TensorMath.RepeatInterleave(source, batchSize: 2, repeats: 3);

        Assert.Equal(
            [1, 2, 3, 1, 2, 3, 1, 2, 3, 4, 5, 6, 4, 5, 6, 4, 5, 6],
            expanded);
    }

    [Fact]
    public void ReorderBatchRows_PermutesRowsByParentIndices()
    {
        float[] source = [10, 11, 20, 21, 30, 31]; // 3 rows, stride 2
        int[] parents = [2, 0, 2];

        var reordered = TensorMath.ReorderBatchRows(source, batchCount: 3, parentIndices: parents);

        Assert.Equal([30, 31, 10, 11, 30, 31], reordered);
    }

    [Fact]
    public void ArgMax_ThrowsOnEmptySpan()
    {
        Assert.Throws<ArgumentException>(() => TensorMath.ArgMax([]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(513)]
    [InlineData(1023)]
    public void ArgMax_HandlesSimdSizedArraysAndTieBreaking(int targetIndex)
    {
        var values = new float[1024];
        Array.Fill(values, -1.0f);
        values[targetIndex] = 42.5f;
        if (targetIndex + 1 < values.Length)
            values[targetIndex + 1] = 42.5f; // tie should return first index

        Assert.Equal(targetIndex, TensorMath.ArgMax(values));
    }

    [Fact]
    public void LogSumExp_IsNumericallyStableForLargeLogits()
    {
        float[] logits = [1000f, 1001f, 1002f];
        var scratch = new float[logits.Length];

        float lse = TensorMath.LogSumExp(logits, scratch);

        double expected = 1002.0 + Math.Log(Math.Exp(-2.0) + Math.Exp(-1.0) + 1.0);
        Assert.InRange(lse, expected - 1e-3, expected + 1e-3);
    }

    [Fact]
    public void LogSoftmax_HandlesLargeSimdSizedArray()
    {
        var logits = new float[4096];
        for (int i = 0; i < logits.Length; i++)
            logits[i] = (i % 17) * 0.25f - 2.0f;

        var output = new float[logits.Length];
        TensorMath.LogSoftmax(logits, output);

        double probSum = output.Sum(static x => Math.Exp(x));
        Assert.InRange(probSum, 0.999, 1.001);
        Assert.True(output[16] > output[0]);
        Assert.All(output, static v => Assert.True(float.IsFinite(v) && v <= 0f));
    }

    [Fact]
    public void TopK_SpanOverload_HandlesLargeSimdArrayAndTies()
    {
        var values = new float[10000];
        for (int i = 0; i < values.Length; i++)
            values[i] = -10.0f;

        values[3] = 5.0f;
        values[5000] = 9.0f;
        values[5001] = 9.0f;
        values[9999] = 7.5f;

        var top = new (int Index, float Value)[4];
        TensorMath.TopK(values, top);

        Assert.Equal((5000, 9.0f), top[0]);
        Assert.Equal((5001, 9.0f), top[1]);
        Assert.Equal((9999, 7.5f), top[2]);
        Assert.Equal((3, 5.0f), top[3]);
    }

    [Fact]
    public void TopK_SpanOverload_PadsWithNegativeInfinityWhenKExceedsLength()
    {
        float[] values = [1.5f, 3.0f];
        var top = new (int Index, float Value)[4];

        TensorMath.TopK(values, top);

        Assert.Equal((1, 3.0f), top[0]);
        Assert.Equal((0, 1.5f), top[1]);
        Assert.Equal((-1, float.NegativeInfinity), top[2]);
        Assert.Equal((-1, float.NegativeInfinity), top[3]);
    }

    [Fact]
    public void GatherBatchRows_SupportsReorderShrinkAndExpand()
    {
        float[] source = [1, 2, 3, 4, 5, 6]; // 3 rows, stride 2

        var reordered = new float[6];
        TensorMath.GatherBatchRows<float>(source, 3, [2, 0, 1], reordered);
        Assert.Equal([5, 6, 1, 2, 3, 4], reordered);

        var shrunk = new float[4];
        TensorMath.GatherBatchRows<float>(source, 3, [0, 2], shrunk);
        Assert.Equal([1, 2, 5, 6], shrunk);

        var expanded = new float[8];
        TensorMath.GatherBatchRows<float>(source, 3, [1, 1, 2, 2], expanded);
        Assert.Equal([3, 4, 3, 4, 5, 6, 5, 6], expanded);
    }
}
