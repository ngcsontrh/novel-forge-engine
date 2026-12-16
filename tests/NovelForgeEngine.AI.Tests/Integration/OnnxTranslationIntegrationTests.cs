namespace NovelForgeEngine.AI.Tests.Integration;

public sealed class OnnxModelFixture : IDisposable
{
    public string? ModelDirectory { get; }
    internal MarianTokenizer? Tokenizer { get; }
    internal OnnxMarianTranslator? Translator { get; }

    public OnnxModelFixture()
    {
        ModelDirectory = FindModelDirectory();
        if (ModelDirectory is null)
            return;

        Tokenizer = new MarianTokenizer(ModelDirectory);
        Translator = new OnnxMarianTranslator(new TranslationOptions
        {
            ModelDirectory = ModelDirectory,
            NumBeams = 4,
            BatchSize = 4,
            MaxNewTokens = 256,
            EnableT2S = true,
            EnablePostProcessing = true,
        });
    }

    private static string? FindModelDirectory()
    {
        string? envDir = Environment.GetEnvironmentVariable("NOVELFORGE_MODEL_DIR");
        if (!string.IsNullOrWhiteSpace(envDir) && Directory.Exists(envDir))
            return Path.GetFullPath(envDir);

        string[] candidates =
        [
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "HachimiMT-60-QT-ONNX-FP32")),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "NovelForgeEngine.API", "bin", "Debug", "net11.0", "HachimiMT-60-QT-ONNX-FP32")),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "HachimiMT-60-QT-ONNX-FP32")),
        ];

        return candidates.FirstOrDefault(Directory.Exists);
    }

    public void Dispose()
    {
        Translator?.Dispose();
    }
}

public sealed class OnnxTranslationIntegrationTests(OnnxModelFixture fixture) : IClassFixture<OnnxModelFixture>
{
    private void RequireModel()
    {
        if (fixture.Tokenizer is null || fixture.Translator is null)
            Assert.Skip("ONNX model directory not found locally; skipping integration test.");
    }

    [Fact]
    public void MarianTokenizer_NormalizesFullwidthPunctuationAndAppendsEos()
    {
        RequireModel();
        var tokenizer = fixture.Tokenizer!;

        var fullwidthIds = tokenizer.Encode("你好，世界！");
        var asciiIds = tokenizer.Encode("你好,世界!");

        Assert.Equal(asciiIds, fullwidthIds);
        Assert.Equal(tokenizer.EosTokenId, fullwidthIds[^1]);
    }

    [Fact]
    public void TextChunker_BuildPlan_IsolatesChapterHeadingsAndSplitsLongParagraphs()
    {
        RequireModel();
        var tokenizer = fixture.Tokenizer!;

        var longParagraph = string.Concat(Enumerable.Repeat("夜色深沉，山林间寒风呼啸，一轮明月高悬于九天之上。", 12));
        var doc = $"第一章 初入仙途\n{longParagraph}\n短句一。\n短句二。";

        var plan = TextChunker.BuildPlan(doc, tokenizer);

        Assert.Equal(4, plan.LineCount);
        Assert.Single(plan.Batches[0]);
        Assert.Equal("第一章 初入仙途", plan.Batches[0][0].Text);

        var longParagraphChunks = plan.Batches.SelectMany(b => b).Where(c => c.LineIndex == 1).ToList();
        Assert.True(longParagraphChunks.Count > 1);
        Assert.All(longParagraphChunks, c =>
        {
            Assert.True(c.Text.Length <= TextChunker.MaxChunkChars);
            Assert.True(tokenizer.CountTokens(c.Text) <= TextChunker.MaxChunkTokens);
        });
    }

    [Fact]
    public void OnnxMarianTranslator_Translate_ProducesCleanVietnameseWithBalancedQuotes()
    {
        RequireModel();
        var translator = fixture.Translator!;

        var result = translator.Translate("林尘握紧长剑，冷声道：“这一世，我定要踏破虚空！”");

        Assert.NotEmpty(result.Text);
        Assert.True(result.OutputTokens > 0);
        Assert.Equal(1, result.ChunkCount);
        Assert.DoesNotContain("“ ", result.Text);
        Assert.DoesNotContain(" ”", result.Text);
        Assert.Equal(result.Text.Count(c => c == '“'), result.Text.Count(c => c == '”'));
    }

    [Fact]
    public void OnnxMarianTranslator_Translate_AppliesGlossaryAndSupportsGreedyOverride()
    {
        RequireModel();
        var translator = fixture.Translator!;

        GlossaryEntry[] glossary = [new("青云宗", "Thanh Vân Kiếm Phái", Enabled: true)];
        var result = translator.Translate(
            "林尘望向青云宗。",
            glossary,
            new TranslationRequestOptions(NumBeams: 1));

        Assert.Contains("Thanh Vân Kiếm Phái", result.Text);
    }

    [Fact]
    public void OnnxMarianTranslator_TranslateChapters_TranslatesBatchWithTitles()
    {
        RequireModel();
        var translator = fixture.Translator!;

        ChapterInput[] chapters =
        [
            new("ch-1", "夜色深沉，山林间寒风呼啸。", "第一章 初入仙途"),
            new("ch-2", "“狂妄小儿，受死！”厉无涯挥刀斩下。", "第二章 剑鸣九霄"),
        ];

        var batch = translator.TranslateChapters(chapters);

        Assert.Equal(2, batch.Chapters.Count);
        Assert.Equal("ch-1", batch.Chapters[0].Id);
        Assert.Equal("ch-2", batch.Chapters[1].Id);
        Assert.False(string.IsNullOrWhiteSpace(batch.Chapters[0].Title));
        Assert.False(string.IsNullOrWhiteSpace(batch.Chapters[1].Title));
        Assert.False(string.IsNullOrWhiteSpace(batch.Chapters[0].Translation));
        Assert.False(string.IsNullOrWhiteSpace(batch.Chapters[1].Translation));
        Assert.Equal(2, batch.TotalChunks);
        Assert.True(batch.TotalOutputTokens > 0);
    }
}
