namespace NovelForgeEngine.AI.Tests.TextProcessing;

public sealed class TranslationPostProcessorTests
{
    [Fact]
    public void CleanLine_RemovesSpaceAfterOpeningQuoteAndBeforeClosingQuote()
    {
        var result = TranslationPostProcessor.CleanLine("Lâm Trần nói: “ Đời này ta nhất định thành tiên! ”");

        Assert.Equal("Lâm Trần nói: “Đời này ta nhất định thành tiên!”", result);
    }

    [Fact]
    public void CleanLine_ConvertsNestedQuotesToSingleCurlyQuotes()
    {
        var result = TranslationPostProcessor.CleanLine("“ Hắn từng nói \" Đừng lùi bước \" rồi mà! ”");

        Assert.Equal("“Hắn từng nói ‘Đừng lùi bước’ rồi mà!”", result);
    }

    [Fact]
    public void CleanLine_ConvertsCjkCornerAndFullwidthQuotesWithNesting()
    {
        var result = TranslationPostProcessor.CleanLine("「 Hắn nói 『 Tuyệt đối không thể 』 rồi bỏ đi. 」");

        Assert.Equal("“Hắn nói ‘Tuyệt đối không thể’ rồi bỏ đi.”", result);
    }

    [Fact]
    public void CleanLine_BalancesMissingClosingQuote()
    {
        var result = TranslationPostProcessor.CleanLine("Lâm Trần lạnh giọng nói: “Ta sẽ không tha cho ngươi!");

        Assert.Equal("Lâm Trần lạnh giọng nói: “Ta sẽ không tha cho ngươi!”", result);
    }

    [Fact]
    public void CleanLine_BalancesMissingOpeningQuoteAfterColon()
    {
        var result = TranslationPostProcessor.CleanLine("Lâm Trần lạnh giọng nói: Ta sẽ không tha cho ngươi!”");

        Assert.Equal("Lâm Trần lạnh giọng nói: “Ta sẽ không tha cho ngươi!”", result);
    }

    [Fact]
    public void CleanLine_RecoversQuotesWhenSourceLineWasWrappedInQuotes()
    {
        var result = TranslationPostProcessor.CleanLine(
            "Huyết hải vô nhai, vạn quỷ phệ tâm!",
            sourceLine: "“血海无涯，万鬼噬心！”");

        Assert.Equal("“Huyết hải vô nhai, vạn quỷ phệ tâm!”", result);
    }

    [Fact]
    public void CleanLine_PreservesEnglishApostrophesWhileConvertingStandaloneSingleQuotes()
    {
        var result = TranslationPostProcessor.CleanLine("He said: 'don't move!'");

        Assert.Equal("He said: ‘Don't move!’", result);
    }

    [Fact]
    public void CleanLine_CapitalizesDialogueStartAndFixesAdjacentSpacing()
    {
        var result = TranslationPostProcessor.CleanLine("“tiểu nhi cuồng vọng!”Lệ Vô Nhai cười lạnh:“ ếch ngồi đáy giếng!”");

        Assert.Equal("“Tiểu nhi cuồng vọng!” Lệ Vô Nhai cười lạnh: “Ếch ngồi đáy giếng!”", result);
    }

    [Fact]
    public void CleanLine_RemovesSpacesInsideFullwidthBracketsAndBeforePunctuation()
    {
        var result = TranslationPostProcessor.CleanLine("【 Thông báo 】 Hắn dừng lại , rồi hỏi ?");

        Assert.Equal("【Thông báo】 Hắn dừng lại, rồi hỏi?", result);
    }

    [Fact]
    public void Clean_PreservesLineBreaksAcrossParagraphs()
    {
        var input = "Chương 1\n\nLâm Trần nói: “ đi thôi! ”";
        var result = TranslationPostProcessor.Clean(input);

        Assert.Equal("Chương 1\n\nLâm Trần nói: “Đi thôi!”", result);
    }

    [Fact]
    public void FormatChapterText_CollapsesExcessBlankLinesAndTrimsWhitespace()
    {
        var input = "  First line  \r\n\r\n\r\n\r\n Second line \n \n Third line  ";
        var result = TranslationPostProcessor.FormatChapterText(input);

        Assert.Equal("First line\n\nSecond line\n\nThird line", result);
        Assert.Equal("First line\nSecond line", TranslationPostProcessor.FormatChapterText("First line\nSecond line"));
    }

    [Fact]
    public void Clean_AppliesChapterFormattingAfterCleaningLines()
    {
        var input = "\r\n\r\n  Chương 1  \r\n\r\n\r\n\r\n  Lâm Trần nói: \" đi thôi! \"  \n\n\n";
        var result = TranslationPostProcessor.Clean(input);

        Assert.Equal("Chương 1\n\nLâm Trần nói: “Đi thôi!”", result);
    }
}
