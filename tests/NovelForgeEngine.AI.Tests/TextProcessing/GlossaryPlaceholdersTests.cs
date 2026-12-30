namespace NovelForgeEngine.AI.Tests.TextProcessing;

public sealed class GlossaryPlaceholdersTests
{
    private static CompiledGlossary Compile(params GlossaryEntry[] entries) =>
        TextChunker.PrepareGlossary(entries)!;

    [Fact]
    public void TryPrepare_ReturnsNullPlanWhenNoGlossaryMatches()
    {
        var compiled = Compile(new GlossaryEntry("青云宗", "Thanh Vân Tông", Enabled: true));

        bool ok = GlossaryPlaceholders.TryPrepare("夜色深沉，寒风呼啸。", compiled, out var plan);

        Assert.True(ok);
        Assert.Null(plan);
    }

    [Fact]
    public void TryPrepare_AssignsSingleDigitPlaceholdersAndReusesRepeatedTerms()
    {
        var compiled = Compile(
            new("林尘", "Lâm Trần", Enabled: true),
            new("青云宗", "Thanh Vân Tông", Enabled: true),
            new("青云宗主", "Thanh Vân Tông Chủ", Enabled: true));

        bool ok = GlossaryPlaceholders.TryPrepare("林尘拜见青云宗主，随后林尘返回青云宗。", compiled, out var plan);

        Assert.True(ok);
        Assert.NotNull(plan);
        Assert.Equal("P0X拜见P1X，随后P0X返回P2X。", plan.Text);
        Assert.Equal(3, plan.Entries.Count);
        Assert.Equal(new PlaceholderEntry("P0X", "Lâm Trần", 2), plan.Entries[0]);
        Assert.Equal(new PlaceholderEntry("P1X", "Thanh Vân Tông Chủ", 1), plan.Entries[1]);
        Assert.Equal(new PlaceholderEntry("P2X", "Thanh Vân Tông", 1), plan.Entries[2]);
    }

    [Fact]
    public void TryPrepare_ResetsNumberingPerChunk()
    {
        var compiled = Compile(
            new("林尘", "Lâm Trần", Enabled: true),
            new("苏牧", "Tô Mục", Enabled: true));

        Assert.True(GlossaryPlaceholders.TryPrepare("林尘出发。", compiled, out var first));
        Assert.True(GlossaryPlaceholders.TryPrepare("苏牧等待。", compiled, out var second));

        Assert.Equal("P0X出发。", first!.Text);
        Assert.Equal("P0X等待。", second!.Text);
    }

    [Fact]
    public void TryPrepare_MatchesCaseInsensitivelyAndReusesSamePlaceholder()
    {
        var compiled = Compile(new GlossaryEntry("HP", "Máu", Enabled: true));

        bool ok = GlossaryPlaceholders.TryPrepare("恢复hp和HP值", compiled, out var plan);

        Assert.True(ok);
        Assert.NotNull(plan);
        Assert.Equal("恢复P0X和P0X值", plan.Text);
        Assert.Single(plan.Entries);
        Assert.Equal(2, plan.Entries[0].ExpectedCount);
    }

    [Fact]
    public void TryPrepare_ReturnsFalseWhenSourceAlreadyContainsPlaceholderPattern()
    {
        var compiled = Compile(new GlossaryEntry("林尘", "Lâm Trần", Enabled: true));

        bool ok = GlossaryPlaceholders.TryPrepare("编号P0X对应的林尘。", compiled, out var plan);

        Assert.False(ok);
        Assert.Null(plan);
    }

    [Fact]
    public void TryPrepare_ReturnsFalseWhenDistinctTermsExceedLimit()
    {
        GlossaryEntry[] entries =
        [
            new("甲", "Giáp"),
            new("乙", "Ất"),
            new("丙", "Bính"),
            new("丁", "Đinh"),
            new("戊", "Mậu"),
            new("己", "Kỷ"),
            new("庚", "Canh"),
            new("辛", "Tân"),
            new("壬", "Nhâm"),
            new("癸", "Quý"),
        ];
        var compiled = Compile(entries);

        Assert.True(GlossaryPlaceholders.TryPrepare("甲乙丙丁戊己庚辛", compiled, out var eightPlan));
        Assert.NotNull(eightPlan);
        Assert.Equal(GlossaryPlaceholders.MaxDistinctTerms, eightPlan.Entries.Count);

        Assert.False(GlossaryPlaceholders.TryPrepare("甲乙丙丁戊己庚辛壬", compiled, out var ninePlan));
        Assert.Null(ninePlan);
    }

    [Fact]
    public void TryRestore_RestoresExactMatchesAndSpacesAdjacentTargets()
    {
        var plan = new PlaceholderPlan(
            "P0XP1X nhìn về phía P2X.",
            [
                new("P0X", "Trần Mặc Ngôn", 1),
                new("P1X", "Lục Tri Hành", 1),
                new("P2X", "Thanh Vân Tông", 1),
            ]);

        bool ok = GlossaryPlaceholders.TryRestore("P0XP1X nhìn về phía P2X.", plan, out string restored);

        Assert.True(ok);
        Assert.Equal("Trần Mặc Ngôn Lục Tri Hành nhìn về phía Thanh Vân Tông.", restored);
    }

    [Fact]
    public void TryRestore_RejectsMissingDuplicatedOrCorruptedPlaceholders()
    {
        var plan = new PlaceholderPlan(
            "P0X gặp P1X.",
            [
                new("P0X", "Lâm Trần", 1),
                new("P1X", "Tô Mục", 1),
            ]);

        Assert.False(GlossaryPlaceholders.TryRestore("P0X gặp người lạ.", plan, out _));
        Assert.False(GlossaryPlaceholders.TryRestore("P0X gặp P1X và P1X.", plan, out _));
        Assert.False(GlossaryPlaceholders.TryRestore("P0X gặp P11X.", plan, out _));
        Assert.False(GlossaryPlaceholders.TryRestore("P0X gặp P1X và P9X.", plan, out _));
        Assert.False(GlossaryPlaceholders.TryRestore(string.Empty, plan, out _));
    }

    [Fact]
    public void SplitToTermBudget_LeavesChunkIntactWhenWithinLimit()
    {
        var compiled = Compile(
            new("林尘", "Lâm Trần"),
            new("苏牧", "Tô Mục"));

        var pieces = GlossaryPlaceholders.SplitToTermBudget("林尘看着苏牧，微微一笑。", compiled);

        Assert.Single(pieces);
        Assert.Equal("林尘看着苏牧，微微一笑。", pieces[0]);
    }

    [Fact]
    public void SplitToTermBudget_SplitsAtPunctuationToFitEachPieceWithinNineTerms()
    {
        GlossaryEntry[] entries =
        [
            new("甲", "Giáp"),
            new("乙", "Ất"),
            new("丙", "Bính"),
            new("丁", "Đinh"),
            new("戊", "Mậu"),
            new("己", "Kỷ"),
            new("庚", "Canh"),
            new("辛", "Tân"),
            new("壬", "Nhâm"),
            new("癸", "Quý"),
            new("子", "Tý"),
        ];
        var compiled = Compile(entries);

        var pieces = GlossaryPlaceholders.SplitToTermBudget("甲乙丙丁戊己，庚辛壬癸子。", compiled);

        Assert.Equal(2, pieces.Count);
        Assert.Equal("甲乙丙丁戊己，", pieces[0]);
        Assert.Equal("庚辛壬癸子。", pieces[1]);
        Assert.All(pieces, p => Assert.True(GlossaryPlaceholders.TryPrepare(p, compiled, out _)));
    }

    [Fact]
    public void SplitToTermBudget_ReturnsIndivisibleClauseIntactForFallback()
    {
        GlossaryEntry[] entries =
        [
            new("甲", "Giáp"),
            new("乙", "Ất"),
            new("丙", "Bính"),
            new("丁", "Đinh"),
            new("戊", "Mậu"),
            new("己", "Kỷ"),
            new("庚", "Canh"),
            new("辛", "Tân"),
            new("壬", "Nhâm"),
            new("癸", "Quý"),
        ];
        var compiled = Compile(entries);

        var pieces = GlossaryPlaceholders.SplitToTermBudget("甲乙丙丁戊己庚辛壬癸", compiled);

        Assert.Single(pieces);
        Assert.False(GlossaryPlaceholders.TryPrepare(pieces[0], compiled, out _));
    }
}
