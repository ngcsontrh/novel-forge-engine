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
}
