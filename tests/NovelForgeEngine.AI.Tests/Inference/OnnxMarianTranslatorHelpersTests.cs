namespace NovelForgeEngine.AI.Tests.Inference;

public sealed class OnnxMarianTranslatorHelpersTests
{
    [Theory]
    [InlineData(1, 512, 35)]
    [InlineData(10, 512, 62)]
    [InlineData(50, 512, 182)]
    [InlineData(160, 512, 512)]
    [InlineData(200, 512, 512)]
    [InlineData(100, 64, 64)]
    public void ComputeDynamicMaxNewTokens_CapsShortSourcesWithoutExceedingConfiguredLimit(
        int maxSrcLen,
        int configuredMaxNewTokens,
        int expected)
    {
        Assert.Equal(expected, OnnxMarianTranslator.ComputeDynamicMaxNewTokens(maxSrcLen, configuredMaxNewTokens));
    }

    [Fact]
    public void OrderByLengthDescending_SortsDescendingWithStableTieBreaking()
    {
        int[][] encoded =
        [
            [1, 2],          // idx 0, len 2
            [1, 2, 3, 4],    // idx 1, len 4
            [1, 2],          // idx 2, len 2
            [1, 2, 3, 4, 5], // idx 3, len 5
            [1, 2, 3, 4],    // idx 4, len 4
        ];

        var order = OnnxMarianTranslator.OrderByLengthDescending(encoded);

        Assert.Equal([3, 1, 4, 0, 2], order);
    }

    [Fact]
    public void ReconstructSequence_WalksBeamNodeChainAndAppendsOptionalToken()
    {
        List<OnnxMarianTranslator.BeamNode> pool =
        [
            new(-1, 10, 1), // 0: [10]
            new(0, 20, 2),  // 1: [10, 20]
            new(0, 25, 2),  // 2: [10, 25]
            new(1, 30, 3),  // 3: [10, 20, 30]
        ];

        Assert.Equal([10, 20, 30], OnnxMarianTranslator.ReconstructSequence(pool, leafIndex: 3));
        Assert.Equal([10, 20, 30, 2], OnnxMarianTranslator.ReconstructSequence(pool, leafIndex: 3, appendedToken: 2));
        Assert.Equal([10, 25], OnnxMarianTranslator.ReconstructSequence(pool, leafIndex: 2));
        Assert.Empty(OnnxMarianTranslator.ReconstructSequence(pool, leafIndex: -1));
    }

    [Fact]
    public void BuildCompactBeamIndices_ExpandsMultipleActivePositionsWithoutOverwriting()
    {
        int[] keepActivePositions = [0, 2, 3];
        var destination = new int[keepActivePositions.Length * 4];

        OnnxMarianTranslator.BuildCompactBeamIndices(keepActivePositions, numBeams: 4, destination);

        Assert.Equal(
            [0, 1, 2, 3, 8, 9, 10, 11, 12, 13, 14, 15],
            destination);
    }
}
