namespace NovelForgeEngine.AI.Tests.TextProcessing;

public sealed class TextChunkerTests
{
    [Fact]
    public void SplitByGlossary_ReturnsOriginalTextWhenGlossaryIsNullOrEmpty()
    {
        var partsNull = TextChunker.SplitByGlossary("林尘走进青云宗", null);
        var partsEmpty = TextChunker.SplitByGlossary("林尘走进青云宗", []);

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
    public void JoinTranslatedParts_DoesNotInsertExtraSpaceWhenWhitespaceAlreadyPresent()
    {
        var joined = TextChunker.JoinTranslatedParts(
        [
            ("Xin chào ", false),
            ("Lâm Trần", true),
            ("!", false),
        ]);

        Assert.Equal("Xin chào Lâm Trần !", joined);
    }
}
