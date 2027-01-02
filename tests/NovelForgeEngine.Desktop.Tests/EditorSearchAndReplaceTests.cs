using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.ViewModels;

namespace NovelForgeEngine.Desktop.Tests;

public sealed class EditorSearchAndReplaceTests
{
    private static MainViewModel CreateViewModelWithSampleBook()
    {
        var vm = new MainViewModel();
        var volume = new VolumeItem("v1", "Quyển 1", isExpanded: true);
        var ch1 = new ChapterItem(
            id: "c1",
            volumeId: "v1",
            isSelected: false,
            status: ChapterStatus.Translated,
            origTitle: "第1章 林轩",
            origContent: "林轩踏入青云宗。",
            transTitle: "Chương 1: Lâm Hiên",
            transContent: "Lâm Hiên bước vào Thanh Vân Tông. thanh vân tông rất lớn.");
        var ch2 = new ChapterItem(
            id: "c2",
            volumeId: "v1",
            isSelected: false,
            status: ChapterStatus.Edited,
            origTitle: "第2章 剑意",
            origContent: "他感悟了剑意。",
            transTitle: "Chương 2: Kiếm Ý",
            transContent: "Hắn lĩnh ngộ được Thanh Vân kiếm ý.");
        var book = new BookProject(
            id: "b1",
            title: "Truyện mẫu",
            author: "Tác giả",
            language: "vi",
            tags: string.Empty,
            description: string.Empty,
            sourceFile: "sample.epub",
            updatedDisplay: "01/01/2027",
            updatedTimestamp: 1,
            displayChapterCount: 2,
            hasCover: false,
            coverBitmap: null,
            volumes: [volume],
            chapters: [ch1, ch2],
            activeChapterId: ch1.Id);

        vm.Books.Add(book);
        vm.ActiveBook = book;
        return vm;
    }

    [Fact]
    public void ChapterSearch_FiltersByTitleAndContent_TitleOnly_AndContentOnly()
    {
        var vm = CreateViewModelWithSampleBook();

        // Scope 0: Title & Content (default)
        vm.SelectedChapterSearchScopeIndex = 0;
        vm.ChapterSearchQuery = "Thanh Vân";
        var matchedAll = vm.VisibleTocItems.Where(r => r.IsChapter).Select(r => r.Chapter!.Id).ToList();
        Assert.Equal(["c1", "c2"], matchedAll);

        // Scope 1: Title only
        vm.SelectedChapterSearchScopeIndex = 1;
        var matchedTitle = vm.VisibleTocItems.Where(r => r.IsChapter).Select(r => r.Chapter!.Id).ToList();
        Assert.Empty(matchedTitle);

        vm.ChapterSearchQuery = "Kiếm Ý";
        matchedTitle = vm.VisibleTocItems.Where(r => r.IsChapter).Select(r => r.Chapter!.Id).ToList();
        Assert.Equal(["c2"], matchedTitle);

        // Scope 2: Content only
        vm.SelectedChapterSearchScopeIndex = 2;
        vm.ChapterSearchQuery = "Lâm Hiên";
        var matchedContent = vm.VisibleTocItems.Where(r => r.IsChapter).Select(r => r.Chapter!.Id).ToList();
        Assert.Equal(["c1"], matchedContent);
    }

    [Fact]
    public void FindNextAndPrevious_RespectsMatchCaseAndWrapsAround()
    {
        var vm = CreateViewModelWithSampleBook();
        var selections = new List<(int Start, int Length)>();
        vm.EditorSelectionRequested += (start, len, _) => selections.Add((start, len));

        vm.OpenFindReplaceCommand.Execute(null);
        vm.EditorFindQuery = "Thanh Vân";

        Assert.Equal(2, vm.EditorFindMatchCount);
        Assert.Equal(0, vm.EditorFindMatchIndex);
        Assert.Equal("1/2", vm.EditorFindStatusText);

        vm.FindNextInEditorCommand.Execute(null);
        Assert.Equal(1, vm.EditorFindMatchIndex);
        Assert.Equal("2/2", vm.EditorFindStatusText);

        vm.FindNextInEditorCommand.Execute(null);
        Assert.Equal(0, vm.EditorFindMatchIndex);

        vm.FindPreviousInEditorCommand.Execute(null);
        Assert.Equal(1, vm.EditorFindMatchIndex);

        Assert.NotEmpty(selections);
        Assert.All(selections, s => Assert.Equal("Thanh Vân".Length, s.Length));

        // Case-sensitive finds only 1 occurrence ("Thanh Vân", not "thanh vân")
        vm.EditorFindMatchCase = true;
        Assert.Equal(1, vm.EditorFindMatchCount);
        Assert.Equal("1/1", vm.EditorFindStatusText);
    }

    [Fact]
    public void ReplaceCurrent_AndReplaceAll_UpdateTransContentAndDirtyState()
    {
        var vm = CreateViewModelWithSampleBook();
        vm.OpenFindReplaceCommand.Execute(null);
        vm.EditorFindQuery = "Thanh Vân";
        vm.EditorReplaceText = "Huyền Thiên";
        vm.EditorFindMatchCase = false;

        Assert.Equal(2, vm.EditorFindMatchCount);

        vm.ReplaceCurrentInEditorCommand.Execute(null);
        Assert.Contains("Huyền Thiên Tông", vm.TransContent, StringComparison.Ordinal);
        Assert.Contains("thanh vân tông", vm.TransContent, StringComparison.Ordinal);
        Assert.Equal(1, vm.EditorFindMatchCount);
        Assert.Equal(vm.Loc.EditorUnsavedChapter, vm.EditorDirtyText);

        vm.TransContent = "Thanh Vân ở đây, thanh vân ở kia, Thanh Vân khắp nơi.";
        vm.ReplaceAllInEditorCommand.Execute(null);

        Assert.Equal("Huyền Thiên ở đây, Huyền Thiên ở kia, Huyền Thiên khắp nơi.", vm.TransContent);
        Assert.Equal(0, vm.EditorFindMatchCount);
        Assert.Equal(vm.Loc.EditorFindNoMatches, vm.EditorFindStatusText);
    }

    [Fact]
    public async Task BookFindReplace_FindsNavigatesAndReplacesAcrossAllChapters()
    {
        var vm = CreateViewModelWithSampleBook();
        vm.OpenBookFindReplaceCommand.Execute(null);
        vm.BookFindQuery = "Thanh Vân";
        vm.BookReplaceText = "Huyền Thiên";

        // 2 in ch1 + 1 in ch2 = 3 matches across 2 chapters
        Assert.Equal(3, vm.BookFindMatchCount);
        Assert.Equal(vm.Loc.FormatEditorFindStatusAll(1, 3, 2), vm.BookFindStatusText);
        Assert.Equal("c1", vm.ActiveChapter?.Id);

        // Next -> still c1 (2nd match), Next -> jumps to c2 (3rd match)
        vm.FindNextInBookCommand.Execute(null);
        Assert.Equal("c1", vm.ActiveChapter?.Id);
        Assert.Equal(1, vm.BookFindMatchIndex);

        vm.FindNextInBookCommand.Execute(null);
        Assert.Equal("c2", vm.ActiveChapter?.Id);
        Assert.Equal(2, vm.BookFindMatchIndex);

        // Replace All across all chapters opens confirmation dialog
        vm.ReplaceAllInBookCommand.Execute(null);
        Assert.True(vm.IsConfirmDialogOpen);
        vm.ConfirmOkCommand.Execute(null);

        // Yield briefly for the async replace handler to finish
        await Task.Delay(50, TestContext.Current.CancellationToken);

        Assert.Equal(0, vm.BookFindMatchCount);
        Assert.DoesNotContain("Thanh Vân", vm.ActiveBook!.Chapters[0].TransContent, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Thanh Vân", vm.ActiveBook!.Chapters[1].TransContent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Huyền Thiên", vm.ActiveBook!.Chapters[0].TransContent, StringComparison.Ordinal);
        Assert.Contains("Huyền Thiên", vm.ActiveBook!.Chapters[1].TransContent, StringComparison.Ordinal);
    }

    [Fact]
    public void BookFind_FiltersTocToMatchedChapters_AndPublishesHighlights()
    {
        var vm = CreateViewModelWithSampleBook();
        IReadOnlyList<(int Start, int Length, bool IsActive)> latestHighlights = [];
        IReadOnlyList<(int Start, int Length, bool IsActive)> latestTitleHighlights = [];
        vm.EditorHighlightsChanged += h => latestHighlights = h;
        vm.EditorTitleHighlightsChanged += h => latestTitleHighlights = h;

        vm.OpenBookFindReplaceCommand.Execute(null);
        vm.BookFindQuery = "Kiếm ý";

        // Only c2 contains "kiếm ý" (once in title, once in content)
        var tocIds = vm.VisibleTocItems.Where(r => r.IsChapter).Select(r => r.Chapter!.Id).ToList();
        Assert.Equal(["c2"], tocIds);

        // Active chapter switched to c2 and highlights published for both title and body
        Assert.Equal("c2", vm.ActiveChapter?.Id);
        Assert.Single(latestTitleHighlights);
        Assert.True(latestTitleHighlights[0].IsActive);
        Assert.Equal("Kiếm ý".Length, latestTitleHighlights[0].Length);
        Assert.Single(latestHighlights);
        Assert.False(latestHighlights[0].IsActive);
        Assert.Equal("Kiếm ý".Length, latestHighlights[0].Length);

        // Closing book find restores full TOC and clears highlights
        vm.CloseBookFindReplaceCommand.Execute(null);
        tocIds = vm.VisibleTocItems.Where(r => r.IsChapter).Select(r => r.Chapter!.Id).ToList();
        Assert.Equal(["c1", "c2"], tocIds);
        Assert.Empty(latestHighlights);
        Assert.Empty(latestTitleHighlights);
    }
}
