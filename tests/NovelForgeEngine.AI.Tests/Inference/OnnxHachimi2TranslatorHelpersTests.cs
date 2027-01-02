namespace NovelForgeEngine.AI.Tests.Inference;

public sealed class OnnxHachimi2TranslatorHelpersTests
{
    [Fact]
    public void SelectTopK_SuppressesEosAtStepZero()
    {
        // 1 active item, 1 beam, vocab size 4 (EOS = 2 has highest raw logit)
        float[] logits = [1.0f, 3.0f, 10.0f, 2.0f];
        float[] prevScores = [0f];

        var (scores, origins, tokens) = OnnxHachimi2Translator.SelectTopK(
            logits,
            prevScores,
            activeCount: 1,
            currentBeams: 1,
            vocabSize: 4,
            width: 2,
            eosTokenId: 2,
            suppressEos: true);

        Assert.Equal([1, 3], tokens);
        Assert.Equal([0, 0], origins);
        Assert.True(scores[0] > scores[1]);
        Assert.All(scores, s => Assert.True(float.IsFinite(s)));
    }

    [Fact]
    public void SelectTopK_CombinesScoresAcrossBeamsAndTracksOrigins()
    {
        // 1 active item, 2 live beams, vocab size 3
        float[] logits =
        [
            0.0f, 5.0f, 0.0f, // beam 0 favors token 1
            4.0f, 0.0f, 1.0f, // beam 1 favors token 0
        ];
        float[] prevScores = [-1.0f, -0.5f];

        var (scores, origins, tokens) = OnnxHachimi2Translator.SelectTopK(
            logits,
            prevScores,
            activeCount: 1,
            currentBeams: 2,
            vocabSize: 3,
            width: 2,
            eosTokenId: 2,
            suppressEos: false);

        Assert.Equal([0, 1], tokens);
        Assert.Equal([1, 0], origins);
        Assert.True(scores[0] > scores[1]);
    }

    [Fact]
    public void Hachimi2TranslatorProvider_ValidatesRequiredFiles()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"nf-h2-test-{Guid.NewGuid():N}");
        var provider = new Hachimi2TranslatorProvider();

        try
        {
            Assert.Equal(ModelArchitectures.Hachimi2, provider.Architecture);
            Assert.False(provider.HasRequiredFiles(tempDir));

            Directory.CreateDirectory(tempDir);
            string[] files = ["encoder.onnx", "decoder.onnx", "config.json", "vocab.json", "source.spm"];
            foreach (var file in files)
                File.WriteAllBytes(Path.Combine(tempDir, file), []);

            Assert.False(provider.HasRequiredFiles(tempDir));

            File.WriteAllBytes(Path.Combine(tempDir, "target.spm"), []);
            Assert.True(provider.HasRequiredFiles(tempDir));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
