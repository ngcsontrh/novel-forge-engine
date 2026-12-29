namespace NovelForgeEngine.AI.Tests.TextProcessing;

public sealed class TextChunkerTests
{
    [Fact]
    public void SplitByGlossary_ReturnsOriginalTextWhenGlossaryIsNullOrEmpty()
    {
        var partsNull = TextChunker.SplitByGlossary("林尘走进青云宗", (IReadOnlyList<GlossaryEntry>?)null);
        var partsCompiledNull = TextChunker.SplitByGlossary("林尘走进青云宗", (CompiledGlossary?)null);
        var partsEmpty = TextChunker.SplitByGlossary("林尘走进青云宗", []);

        Assert.Single(partsCompiledNull);
        Assert.Equal(("林尘走进青云宗", (string?)null), partsCompiledNull[0]);

        Assert.Single(partsNull);
        Assert.Equal(("林尘走进青云宗", (string?)null), partsNull[0]);
        Assert.Single(partsEmpty);
        Assert.Equal(("林尘走进青云宗", (string?)null), partsEmpty[0]);
    }

    [Fact]
    public void SplitByGlossary_PrefersLongestMatchAndIgnoresDisabledEntries()
    {
        GlossaryEntry[] glossary =
        [
            new("青云宗", "Thanh Vân Tông", Enabled: true),
            new("青云宗主", "Thanh Vân Tông Chủ", Enabled: true),
            new("林尘", "Lâm Trần", Enabled: false),
        ];

        var parts = TextChunker.SplitByGlossary("林尘拜见青云宗主于青云宗。", glossary);

        Assert.Equal(
        [
            ("林尘拜见", null),
            ("青云宗主", "Thanh Vân Tông Chủ"),
            ("于", null),
            ("青云宗", "Thanh Vân Tông"),
            ("。", null),
        ], parts);
    }

    [Fact]
    public void SplitByGlossary_MatchesCaseInsensitively()
    {
        GlossaryEntry[] glossary = [new("HP", "Máu", Enabled: true)];

        var parts = TextChunker.SplitByGlossary("恢复hp值", glossary);

        Assert.Equal(
        [
            ("恢复", null),
            ("HP", "Máu"),
            ("值", null),
        ], parts);
    }

    [Fact]
    public void JoinTranslatedParts_InsertsSpaceAroundGlossaryAsciiBoundariesWithoutDuplicatingSpaces()
    {
        var joined = TextChunker.JoinTranslatedParts(
        [
            ("Hắn nhìn về phía", false),
            ("Thanh Vân Tông", true),
            ("rồi mỉm cười.", false),
        ]);

        Assert.Equal("Hắn nhìn về phía Thanh Vân Tông rồi mỉm cười.", joined);
    }

    [Fact]
    public void JoinTranslatedParts_DoesNotInsertExtraSpaceWhenWhitespaceOrClosingPunctuationPresent()
    {
        var joined = TextChunker.JoinTranslatedParts(
        [
            ("Xin chào ", false),
            ("Lâm Trần", true),
            ("!", false),
        ]);

        Assert.Equal("Xin chào Lâm Trần!", joined);
    }

    [Fact]
    public void JoinTranslatedParts_InsertsSpaceAroundVietnameseAccentedBoundaries()
    {
        var joined = TextChunker.JoinTranslatedParts(
        [
            ("Hắn là", false),
            ("Độc Cô", true),
            ("đã đến", false),
            ("Ô Thản Thành", true),
            (".", false),
        ]);

        Assert.Equal("Hắn là Độc Cô đã đến Ô Thản Thành.", joined);
    }

    [Fact]
    public void JoinTranslatedParts_FormatsAdjacentNamesWithCommaAndQuotes()
    {
        var joined = TextChunker.JoinTranslatedParts(
        [
            ("“", false),
            ("Dương Kế Dũng", true),
            (",", false),
            ("Lục Minh", true),
            ("!”", false),
        ]);

        Assert.Equal("“Dương Kế Dũng, Lục Minh!”", joined);
    }

    [Fact]
    public void JoinTranslatedParts_LowercasesLeadingWordAfterGlossaryMidSentence()
    {
        var joined = TextChunker.JoinTranslatedParts(
        [
            ("Chu Bạch", true),
            ("Lúc này một thân đồ ngủ", false),
        ]);

        Assert.Equal("Chu Bạch lúc này một thân đồ ngủ", joined);
    }

    [Fact]
    public void JoinTranslatedParts_PreservesCasingAfterSentenceBoundaryAcronymOrMultiWordProperNoun()
    {
        var afterPeriod = TextChunker.JoinTranslatedParts(
        [
            ("Chu Bạch.", true),
            ("Lúc này hắn chạy.", false),
        ]);
        Assert.Equal("Chu Bạch. Lúc này hắn chạy.", afterPeriod);

        var acronym = TextChunker.JoinTranslatedParts(
        [
            ("Chu Bạch", true),
            ("HP giảm mạnh.", false),
        ]);
        Assert.Equal("Chu Bạch HP giảm mạnh.", acronym);

        var properNoun = TextChunker.JoinTranslatedParts(
        [
            ("Chu Bạch", true),
            ("Trung Quốc rất rộng.", false),
        ]);
        Assert.Equal("Chu Bạch Trung Quốc rất rộng.", properNoun);

        var dialogue = TextChunker.JoinTranslatedParts(
        [
            ("Chu Bạch", true),
            ("“Ai?”", false),
        ]);
        Assert.Equal("Chu Bạch “Ai?”", dialogue);
    }

    [Fact]
    public void TryTranslatePunctuationOnly_MapsCjkPunctuationAndSkipsWords()
    {
        Assert.True(TextChunker.TryTranslatePunctuationOnly("、", out string comma));
        Assert.Equal(",", comma);

        Assert.True(TextChunker.TryTranslatePunctuationOnly("！”", out string exclaimQuote));
        Assert.Equal("!”", exclaimQuote);

        Assert.True(TextChunker.TryTranslatePunctuationOnly("　（……）", out string parens));
        Assert.Equal(" (……)", parens);

        Assert.False(TextChunker.TryTranslatePunctuationOnly("走了进来。", out _));
        Assert.False(TextChunker.TryTranslatePunctuationOnly("123", out _));
    }

    [Fact]
    public void PrepareGlossary_ReturnsNullWhenAllEntriesDisabledOrInvalid()
    {
        GlossaryEntry[] glossary =
        [
            new("林尘", "Lâm Trần", Enabled: false),
            new("", "Empty", Enabled: true),
            new("青云宗", "", Enabled: true),
        ];

        Assert.Null(TextChunker.PrepareGlossary(null));
        Assert.Null(TextChunker.PrepareGlossary([]));
        Assert.Null(TextChunker.PrepareGlossary(glossary));
    }

    [Fact]
    public void SplitByGlossary_Compiled_ReturnsOriginalTextWhenNoMatchFound()
    {
        GlossaryEntry[] glossary =
        [
            new("青云宗", "Thanh Vân Tông", Enabled: true),
            new("HP", "Máu", Enabled: true),
        ];
        var compiled = TextChunker.PrepareGlossary(glossary);
        const string text = "天色渐暗，山风呼啸。";

        var parts = TextChunker.SplitByGlossary(text, compiled);

        Assert.Single(parts);
        Assert.Same(text, parts[0].Text);
        Assert.Null(parts[0].Replacement);
    }

    [Fact]
    public void SplitByGlossary_Compiled_HandlesLargeGlossaryAndOverlappingTerms()
    {
        var glossary = new List<GlossaryEntry>(202);
        for (int i = 0; i < 200; i++)
            glossary.Add(new($"术语{i}", $"Thuật ngữ {i}", Enabled: i % 2 == 0));

        glossary.Add(new("天剑", "Thiên Kiếm", Enabled: true));
        glossary.Add(new("天剑宗", "Thiên Kiếm Tông", Enabled: true));

        var compiled = TextChunker.PrepareGlossary(glossary);
        var parts = TextChunker.SplitByGlossary("林尘加入天剑宗，学习术语42和术语43。", compiled);

        Assert.Equal(
        [
            ("林尘加入", null),
            ("天剑宗", "Thiên Kiếm Tông"),
            ("，学习", null),
            ("术语42", "Thuật ngữ 42"),
            ("和", null),
            ("术语4", "Thuật ngữ 4"),
            ("3。", null),
        ], parts);
    }
}
