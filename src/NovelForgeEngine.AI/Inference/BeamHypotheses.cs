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

            _worstScore = _beams.Min(b => b.Score);
        }
    }

    public bool IsDone(float bestSumLogProbs, int curLen)
    {
        if (_beams.Count < numBeams)
            return false;

        float highestAttainable = bestSumLogProbs / MathF.Pow(curLen, lengthPenalty);
        return _worstScore >= highestAttainable;
    }

    public int[] BestSequence()
    {
        if (_beams.Count == 0)
            return [];
        return _beams.OrderByDescending(b => b.Score).First().Tokens;
    }
}
