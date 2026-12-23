namespace NovelForgeEngine.AI.Tests.TextProcessing;

public sealed class DictionaryMatcherTests
{
    [Fact]
    public void ParseLines_IgnoresCommentsBlanksAndMalformedEntries_AndHandlesEqualsInTarget()
    {
        string[] lines =
        [
            "",
            "   ",
            "# comment line",
            "// another comment",
            "no_separator_here",
            "=MissingSource",
            "MissingTarget=",
            "  杨继勇  =  Dương Kế Dũng  ",
            "花如玉=Hoa Như Ngọc",
            "陆铭=Lục=Minh",
            "花如玉=Hoa Như Ngọc (override)",
        ];

        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        DictionaryMatcher.ParseLines(lines, entries);

        Assert.Equal(3, entries.Count);
        Assert.Equal("Dương Kế Dũng", entries["杨继勇"]);
        Assert.Equal("Hoa Như Ngọc (override)", entries["花如玉"]);
        Assert.Equal("Lục=Minh", entries["陆铭"]);
    }

    [Fact]
    public void ExtractMatches_ReturnsEmptyWhenMatcherOrTextIsEmpty()
    {
        Assert.Empty(DictionaryMatcher.Empty.ExtractMatches("杨继勇与花如玉"));

        var matcher = DictionaryMatcher.Build(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["杨继勇"] = "Dương Kế Dũng",
        });

        Assert.Empty(matcher.ExtractMatches(""));
    }

    [Fact]
    public void ExtractMatches_PrefersLongestMatch_Deduplicates_AndPreservesFirstAppearanceOrder()
    {
        var matcher = DictionaryMatcher.Build(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["上官"] = "Thượng Quan",
            ["上官旭"] = "Thượng Quan Húc",
            ["上官望"] = "Thượng Quan Vọng",
            ["杨继勇"] = "Dương Kế Dũng",
            ["大虎"] = "Đại Hổ",
            ["花如玉"] = "Hoa Như Ngọc",
        });

        var matches = matcher.ExtractMatches("上官旭看向杨继勇，杨继勇却只望着大虎。后来上官望也来了，上官氏震惊。");

        Assert.Equal(
        [
            new GlossaryEntry("上官旭", "Thượng Quan Húc", Enabled: true),
            new GlossaryEntry("杨继勇", "Dương Kế Dũng", Enabled: true),
            new GlossaryEntry("大虎", "Đại Hổ", Enabled: true),
            new GlossaryEntry("上官望", "Thượng Quan Vọng", Enabled: true),
            new GlossaryEntry("上官", "Thượng Quan", Enabled: true),
        ], matches);
    }
}
