namespace NovelForgeEngine.AI.Tests.Inference;

public sealed class BeamHypothesesTests
{
    [Fact]
    public void BestSequence_ReturnsEmptyWhenNoHypothesesAdded()
    {
        var hyps = new BeamHypotheses(numBeams: 4, lengthPenalty: 1.0f);

        Assert.Empty(hyps.BestSequence());
        Assert.False(hyps.IsDone(bestSumLogProbs: -1.0f, curLen: 5));
    }

    [Fact]
    public void Add_KeepsHighestLengthPenalizedHypothesesAndEvictsWorst()
    {
        var hyps = new BeamHypotheses(numBeams: 2, lengthPenalty: 1.0f);

        hyps.Add([10, 2], sumLogProbs: -6.0f);        // score = -6 / 3 = -2.0
        hyps.Add([11, 12, 2], sumLogProbs: -4.0f);    // score = -4 / 4 = -1.0 (best)
        hyps.Add([13, 2], sumLogProbs: -4.5f);        // score = -4.5 / 3 = -1.5 (evicts -2.0)

        Assert.Equal([11, 12, 2], hyps.BestSequence());
    }

    [Fact]
    public void IsDone_ReturnsTrueOnlyWhenFullAndBestAttainableCannotBeatWorst()
    {
        var hyps = new BeamHypotheses(numBeams: 2, lengthPenalty: 1.0f);

        hyps.Add([10, 2], sumLogProbs: -3.0f); // score = -3 / 3 = -1.0
        Assert.False(hyps.IsDone(bestSumLogProbs: -100f, curLen: 5)); // not full yet

        hyps.Add([11, 2], sumLogProbs: -6.0f); // score = -6 / 3 = -2.0 (worst = -2.0)

        // highestAttainable = -5 / 5 = -1.0 > -2.0 -> not done
        Assert.False(hyps.IsDone(bestSumLogProbs: -5.0f, curLen: 5));

        // highestAttainable = -12 / 5 = -2.4 <= -2.0 -> done
        Assert.True(hyps.IsDone(bestSumLogProbs: -12.0f, curLen: 5));
    }
}
