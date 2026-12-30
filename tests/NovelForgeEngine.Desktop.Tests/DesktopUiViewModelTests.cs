using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Dictionary;
using NovelForgeEngine.Desktop.Services.Text;
using NovelForgeEngine.Desktop.ViewModels;

namespace NovelForgeEngine.Desktop.Tests;

public sealed class DesktopUiViewModelTests
{
    [Fact]
    public void Constructor_InitializesMockWorkspaceDefaults()
    {
        var vm = new MainViewModel();

        Assert.Equal(4, vm.Books.Count);
        Assert.Equal(8, vm.TotalChaptersCount);
        Assert.Equal(5, vm.TranslatedChaptersCount);
        Assert.Equal(3, vm.UntranslatedChaptersCount);
        Assert.Equal(3, vm.HistoryEntries.Count);
        Assert.Equal(3, vm.TranslationLogs.Count);
        Assert.Equal(NavPage.Workspace, vm.SelectedPage);
        Assert.Equal("Vấn Đạo Trường Sinh", vm.ActiveBook?.Title);
        Assert.Equal("c1", vm.ActiveChapter?.Id);
        Assert.False(vm.IsDirty);
    }

    [Fact]
    public void SelectBookCommand_SwitchesActiveBookAndRecomputesStats()
    {
        var vm = new MainViewModel();
        var secondBook = vm.Books.Single(b => b.Id == "b2");

        vm.SelectBookCommand.Execute(secondBook);

        Assert.Same(secondBook, vm.ActiveBook);
        Assert.True(secondBook.IsActive);
        Assert.Equal(2, vm.TotalChaptersCount);
        Assert.Equal(1, vm.TranslatedChaptersCount);
        Assert.Equal(1, vm.UntranslatedChaptersCount);
        Assert.Equal(NavPage.Workspace, vm.SelectedPage);
    }

    [Fact]
    public void NormalizeNovelText_ConvertsStraightQuotesAndCollapsesSpaces()
    {
        string input = "  \"Xin chào ,   thế giới !\"  \n\n\n  \"Hôm nay :\"  đẹp trời.  ";
        string actual = NovelTextFormatter.Normalize(input);

        Assert.Equal("“Xin chào, thế giới!”\n\n“Hôm nay:” đẹp trời.", actual);
    }

    [Fact]
    public void SaveChapterAndSaveEdition_UpdatesDirtyStateAndHistory()
    {
        var vm = new MainViewModel();
        vm.TransTitle = "Chương 1: Đã biên tập lại";
        vm.TransContent = "Nội dung mới đã chỉnh sửa.";

        vm.SaveChapterCommand.Execute(null);

        Assert.True(vm.IsDirty);
        Assert.Equal(ChapterStatus.Edited, vm.ActiveChapter?.Status);
        Assert.Equal("Chương 1: Đã biên tập lại", vm.ActiveChapter?.TransTitle);

        int historyBefore = vm.HistoryEntries.Count;
        vm.SaveEditionCommand.Execute(null);

        Assert.False(vm.IsDirty);
        Assert.Equal(historyBefore + 1, vm.HistoryEntries.Count);
        Assert.Contains("Vấn Đạo Trường Sinh", vm.HistoryEntries[0].Title, StringComparison.Ordinal);
    }

    [Fact]
    public void ExportOptions_UpdateSummaryDynamically()
    {
        var vm = new MainViewModel();
        Assert.Equal("JPEG 600px (70%)", vm.ExportCoverSummary);
        Assert.Equal("Mức 9", vm.ExportZipSummary);
        Assert.False(vm.IsSplitValueEnabled);

        vm.SelectedMaxWidthIndex = 2;
        vm.SelectedJpegQualityIndex = 2;
        vm.SelectedZipCompressionIndex = 1;
        vm.SelectedSplitModeIndex = 1;
        vm.ExportSplitValue = 3;

        Assert.Equal("JPEG 800px (85%)", vm.ExportCoverSummary);
        Assert.Equal("Mức 6", vm.ExportZipSummary);
        Assert.True(vm.IsSplitValueEnabled);
        Assert.Contains("3 tệp EPUB", vm.SplitPreviewText, StringComparison.Ordinal);

        vm.ExportIncludeCover = false;
        Assert.Equal("Không nhúng", vm.ExportCoverSummary);
    }

    [Fact]
    public void Dictionary_FormatAndParseRaw_RoundTripsCorrectly()
    {
        string raw = """
            # comment line
            林轩 = Lâm Hiên

            青山镇=Trấn Thanh Sơn
            A=B=C
            invalid_line_without_equals
            """;

        var parsed = DictionaryTextCodec.ParseRaw(raw);

        Assert.Equal(3, parsed.Count);
        Assert.Equal("林轩", parsed[0].Source);
        Assert.Equal("Lâm Hiên", parsed[0].Target);
        Assert.Equal("青山镇", parsed[1].Source);
        Assert.Equal("Trấn Thanh Sơn", parsed[1].Target);
        Assert.Equal("A", parsed[2].Source);
        Assert.Equal("B=C", parsed[2].Target);

        string formatted = DictionaryTextCodec.FormatRaw(parsed);
        Assert.Equal("林轩=Lâm Hiên\n青山镇=Trấn Thanh Sơn\nA=B=C", formatted);
    }

    [Fact]
    public void Dictionary_AddDeleteAndSwitchMode_SyncsTableAndRaw()
    {
        var vm = new MainViewModel();
        Assert.Equal(8, vm.ActiveBook?.DictionaryEntries.Count);
        Assert.Equal("8 mục từ điển", vm.DictionaryCountText);

        vm.NewDictSource = "天剑";
        vm.NewDictTarget = "Thiên Kiếm";
        vm.AddDictionaryEntryCommand.Execute(null);

        Assert.Equal(9, vm.ActiveBook?.DictionaryEntries.Count);
        Assert.True(vm.IsDirty);
        Assert.Contains("天剑=Thiên Kiếm", vm.DictionaryRawText, StringComparison.Ordinal);

        vm.SetDictionaryModeCommand.Execute("raw");
        Assert.True(vm.IsDictionaryRawMode);
        vm.DictionaryRawText = "林轩=Lâm Hiên\n剑道=Kiếm đạo";

        vm.SetDictionaryModeCommand.Execute("table");
        Assert.False(vm.IsDictionaryRawMode);
        Assert.Equal(2, vm.ActiveBook?.DictionaryEntries.Count);
        Assert.Equal("2 mục từ điển", vm.DictionaryCountText);

        var second = vm.FilteredDictionaryEntries[1];
        vm.DeleteDictionaryEntryCommand.Execute(second);
        Assert.Single(vm.FilteredDictionaryEntries);
        Assert.Equal("林轩=Lâm Hiên", vm.DictionaryRawText);
    }

    [Fact]
    public void ImportMockEpub_PrefillsEditablePaneFromOriginal()
    {
        var vm = new MainViewModel();
        var untranslated = vm.ActiveBook!.Chapters.Single(c => c.Id == "c6");
        Assert.Equal(untranslated.OrigTitle, untranslated.TransTitle);
        Assert.Equal(untranslated.OrigContent, untranslated.TransContent);
        Assert.Equal("Chưa dịch", untranslated.SubTitle);

        vm.ImportMockEpubCommand.Execute("truyen_tieng_viet.epub");
        var imported = vm.Books[0];
        var ch = imported.Chapters[0];
        Assert.Equal(ch.OrigTitle, ch.TransTitle);
        Assert.Equal(ch.OrigContent, ch.TransContent);
        Assert.False(string.IsNullOrWhiteSpace(ch.TransContent));
    }
}
