namespace NovelForgeEngine.AI;

/// <summary>
/// Tracks the top finished candidate sequences for a single batch item during beam search,
/// ranking hypotheses by length-penalized log probability.
/// </summary>
internal sealed class BeamHypotheses(int numBeams, float lengthPenalty)
{
    private readonly List<(float Score, int[] Tokens)> _beams = new(numBeams + 1);
    private float _worstScore = float.PositiveInfinity;

    /// <summary>
    /// Adds a finished token sequence if it improves upon the worst tracked hypothesis.
    /// </summary>
    public void Add(int[] tokens, float sumLogProbs)
    {
        float score = sumLogProbs / MathF.Pow(tokens.Length + 1, lengthPenalty);
        if (_beams.Count < numBeams || score > _worstScore)
        {
            _beams.Add((score, tokens));
            if (_beams.Count > numBeams)
            {
                int worstIdx = 0;
                for (int i = 1; i < _beams.Count; i++)
                {
                    if (_beams[i].Score < _beams[worstIdx].Score)
                        worstIdx = i;
                }
                _beams.RemoveAt(worstIdx);
            }

            float worst = _beams[0].Score;
            for (int i = 1; i < _beams.Count; i++)
            {
                if (_beams[i].Score < worst)
                    worst = _beams[i].Score;
            }
            _worstScore = worst;
        }
    }

    /// <summary>
    /// Determines whether enough finished hypotheses exist that the best attainable score
    /// can no longer exceed the worst tracked hypothesis.
    /// </summary>
    public bool IsDone(float bestSumLogProbs, int curLen)
    {
        if (_beams.Count < numBeams)
            return false;

        float highestAttainable = bestSumLogProbs / MathF.Pow(curLen, lengthPenalty);
        return _worstScore >= highestAttainable;
    }

    /// <summary>
    /// Returns the token sequence with the highest length-penalized score.
    /// </summary>
    public int[] BestSequence()
    {
        if (_beams.Count == 0)
            return [];

        int bestIdx = 0;
        float bestScore = _beams[0].Score;
        for (int i = 1; i < _beams.Count; i++)
        {
            if (_beams[i].Score > bestScore)
            {
                bestScore = _beams[i].Score;
                bestIdx = i;
            }
        }
        return _beams[bestIdx].Tokens;
    }
}
