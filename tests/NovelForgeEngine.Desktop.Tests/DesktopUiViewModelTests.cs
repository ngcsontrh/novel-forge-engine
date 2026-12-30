using System.IO.Compression;
using System.Text;
using Microsoft.Data.Sqlite;
using NovelForgeEngine.Desktop.Data;
using NovelForgeEngine.Desktop.Data.Repositories;
using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Dictionary;
using NovelForgeEngine.Desktop.Services.Import;
using NovelForgeEngine.Desktop.Services.Text;
using NovelForgeEngine.Desktop.ViewModels;

namespace NovelForgeEngine.Desktop.Tests;

public sealed class DesktopUiViewModelTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dbPath;

    public DesktopUiViewModelTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"novelforge-vm-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "library.db");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public void Constructor_StartsWithEmptyLibraryAndNoMockData()
    {
        var vm = new MainViewModel();

        Assert.Empty(vm.Books);
        Assert.Empty(vm.HistoryEntries);
        Assert.Empty(vm.TranslationLogs);
        Assert.Empty(vm.AvailableAiModels);
        Assert.Equal(0, vm.TotalChaptersCount);
        Assert.Equal(0, vm.TranslatedChaptersCount);
        Assert.Equal(0, vm.UntranslatedChaptersCount);
        Assert.Equal(NavPage.Import, vm.SelectedPage);
        Assert.Null(vm.ActiveBook);
        Assert.Null(vm.ActiveChapter);
        Assert.False(vm.IsDirty);
    }

    [Fact]
    public async Task ImportEditSaveAndReload_PersistsRealBookInSqlite()
    {
        var ct = TestContext.Current.CancellationToken;
        string epubPath = Path.Combine(_tempDir, "real_book.epub");
        CreateSampleEpub(epubPath);

        using (var factory = new SqliteNovelDbContextFactory(_dbPath))
        {
            var vm = new MainViewModel(
                new EbookImportService(),
                new SqliteBookRepository(factory),
                new SqliteChapterRepository(factory),
                new SqliteDictionaryRepository(factory),
                new SqliteHistoryRepository(factory));
            await vm.LoadLibraryAsync(ct);
            Assert.Empty(vm.Books);
            Assert.Equal(NavPage.Import, vm.SelectedPage);

            await vm.ImportEbookCommand.ExecuteAsync(epubPath);

            Assert.Single(vm.Books);
            Assert.Equal(NavPage.Workspace, vm.SelectedPage);
            Assert.Equal("Vấn Đạo", vm.ActiveBook?.Title);
            Assert.Equal(2, vm.TotalChaptersCount);
            Assert.False(vm.IsDirty);

            // Edit metadata
            vm.MetaTitle = "Vấn Đạo (Đã sửa)";
            vm.MetaAuthor = "Tác Giả Mới";
            Assert.True(vm.IsDirty);

            // Edit chapter
            vm.TransTitle = "Chương 1: Đã biên tập";
            vm.TransContent = "Nội dung đã chỉnh sửa.";
            await vm.SaveChapterCommand.ExecuteAsync(null);
            Assert.Equal(ChapterStatus.Edited, vm.ActiveChapter?.Status);

            // Edit dictionary
            vm.NewDictSource = "林轩";
            vm.NewDictTarget = "Lâm Hiên";
            await vm.AddDictionaryEntryCommand.ExecuteAsync(null);
            Assert.Equal("1 mục từ điển", vm.DictionaryCountText);

            // Save full edition + history snapshot
            await vm.SaveEditionCommand.ExecuteAsync(null);
            Assert.False(vm.IsDirty);
            Assert.Single(vm.HistoryEntries);

            // Virtualized TOC rows contain 1 volume + 2 chapters; collapse leaves only volume row.
            Assert.Equal(3, vm.VisibleTocItems.Count);
            Assert.True(vm.VisibleTocItems[0].IsVolume);
            Assert.True(vm.VisibleTocItems[1].IsChapter);
            Assert.True(vm.VisibleTocItems[2].IsChapter);

            vm.ToggleVolumeCommand.Execute(vm.VisibleTocItems[0].Volume);
            Assert.Single(vm.VisibleTocItems);
            Assert.True(vm.VisibleTocItems[0].IsVolume);

            vm.ToggleVolumeCommand.Execute(vm.VisibleTocItems[0].Volume);
            Assert.Equal(3, vm.VisibleTocItems.Count);

            // Tri-state select-all checkbox: all -> none -> partial -> all
            Assert.True(vm.AllChaptersSelectionState);
            vm.ToggleSelectAllChaptersCommand.Execute(null);
            Assert.False(vm.AllChaptersSelectionState);
            vm.ActiveBook!.Chapters[0].IsSelected = true;
            vm.ChapterSelectionChangedCommand.Execute(null);
            Assert.Null(vm.AllChaptersSelectionState);
            vm.ToggleSelectAllChaptersCommand.Execute(null);
            Assert.True(vm.AllChaptersSelectionState);
        }

        // Reload into a brand-new ViewModel instance backed by the same SQLite database.
        using (var factoryReloaded = new SqliteNovelDbContextFactory(_dbPath))
        {
            var vmReloaded = new MainViewModel(
                new EbookImportService(),
                new SqliteBookRepository(factoryReloaded),
                new SqliteChapterRepository(factoryReloaded),
                new SqliteDictionaryRepository(factoryReloaded),
                new SqliteHistoryRepository(factoryReloaded));
            await vmReloaded.LoadLibraryAsync(ct);

            Assert.Single(vmReloaded.Books);
            Assert.Equal(NavPage.Workspace, vmReloaded.SelectedPage);
            Assert.Equal("Vấn Đạo (Đã sửa)", vmReloaded.ActiveBook?.Title);
            Assert.Equal("Tác Giả Mới", vmReloaded.ActiveBook?.Author);
            Assert.Equal("Chương 1: Đã biên tập", vmReloaded.ActiveChapter?.TransTitle);
            Assert.Equal("Nội dung đã chỉnh sửa.", vmReloaded.ActiveChapter?.TransContent);
            Assert.Equal(ChapterStatus.Edited, vmReloaded.ActiveChapter?.Status);
            Assert.Single(vmReloaded.ActiveBook!.DictionaryEntries);
            Assert.Equal("林轩", vmReloaded.ActiveBook.DictionaryEntries[0].Source);
            Assert.Single(vmReloaded.HistoryEntries);
        }
    }

    [Fact]
    public void NormalizeNovelText_ConvertsStraightQuotesAndCollapsesSpaces()
    {
        string input = "  \"Xin chào ,   thế giới !\"  \n\n\n  \"Hôm nay :\"  đẹp trời.  ";
        string actual = NovelTextFormatter.Normalize(input);

        Assert.Equal("“Xin chào, thế giới!”\n\n“Hôm nay:” đẹp trời.", actual);
    }

    [Fact]
    public void ExportOptions_UpdateSummaryDynamically()
    {
        var vm = new MainViewModel();
        Assert.Equal("Không nhúng", vm.ExportCoverSummary);
        Assert.Equal("Mức 9", vm.ExportZipSummary);
        Assert.False(vm.IsSplitValueEnabled);

        vm.SelectedMaxWidthIndex = 2;
        vm.SelectedJpegQualityIndex = 2;
        vm.SelectedZipCompressionIndex = 1;
        vm.SelectedSplitModeIndex = 1;
        vm.ExportSplitValue = 3;

        Assert.Equal("Mức 6", vm.ExportZipSummary);
        Assert.True(vm.IsSplitValueEnabled);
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
    public async Task Dictionary_AddDeleteAndSwitchMode_SyncsTableAndRaw()
    {
        var ct = TestContext.Current.CancellationToken;
        string epubPath = Path.Combine(_tempDir, "dict_book.epub");
        CreateSampleEpub(epubPath);

        var vm = new MainViewModel();
        await vm.ImportEbookCommand.ExecuteAsync(epubPath);
        Assert.Empty(vm.ActiveBook!.DictionaryEntries);

        vm.NewDictSource = "天剑";
        vm.NewDictTarget = "Thiên Kiếm";
        await vm.AddDictionaryEntryCommand.ExecuteAsync(null);

        Assert.Single(vm.ActiveBook.DictionaryEntries);
        Assert.Contains("天剑=Thiên Kiếm", vm.DictionaryRawText, StringComparison.Ordinal);

        await vm.SetDictionaryModeCommand.ExecuteAsync("raw");
        Assert.True(vm.IsDictionaryRawMode);
        vm.DictionaryRawText = "林轩=Lâm Hiên\n剑道=Kiếm đạo";

        await vm.SetDictionaryModeCommand.ExecuteAsync("table");
        Assert.False(vm.IsDictionaryRawMode);
        Assert.Equal(2, vm.ActiveBook.DictionaryEntries.Count);
        Assert.Equal("2 mục từ điển", vm.DictionaryCountText);

        var second = vm.FilteredDictionaryEntries[1];
        await vm.DeleteDictionaryEntryCommand.ExecuteAsync(second);
        Assert.Single(vm.FilteredDictionaryEntries);
        Assert.Equal("林轩=Lâm Hiên", vm.DictionaryRawText);
        Assert.False(ct.IsCancellationRequested);
    }

    [Fact]
    public async Task Dictionary_EditInTableMode_AutoSavesToSqliteAndExportsFile()
    {
        var ct = TestContext.Current.CancellationToken;
        string epubPath = Path.Combine(_tempDir, "dict_autosave.epub");
        string dictDir = Path.Combine(_tempDir, "dictionary");
        CreateSampleEpub(epubPath);

        var exporter = new DictionaryFileExporter(dictDir);

        using (var factory = new SqliteNovelDbContextFactory(_dbPath))
        {
            var vm = new MainViewModel(
                new EbookImportService(),
                new SqliteBookRepository(factory),
                new SqliteChapterRepository(factory),
                new SqliteDictionaryRepository(factory),
                new SqliteHistoryRepository(factory),
                exporter);
            await vm.LoadLibraryAsync(ct);
            await vm.ImportEbookCommand.ExecuteAsync(epubPath);

            vm.NewDictSource = "林轩";
            vm.NewDictTarget = "Lâm Hiên";
            await vm.AddDictionaryEntryCommand.ExecuteAsync(null);

            string dictFile = exporter.GetFilePath(vm.ActiveBook!.Id, vm.ActiveBook.Title);
            Assert.True(File.Exists(dictFile));
            Assert.Equal("林轩=Lâm Hiên", await File.ReadAllTextAsync(dictFile, ct));

            // Edit directly inside 2-column table cells and wait for debounced auto-save.
            vm.FilteredDictionaryEntries[0].Source = "林轩改";
            vm.FilteredDictionaryEntries[0].Target = "Lâm Hiên (Mới)";

            string expectedLine = "林轩改=Lâm Hiên (Mới)";
            bool saved = false;
            for (int attempt = 0; attempt < 25; attempt++)
            {
                await Task.Delay(100, ct);
                if (string.Equals(vm.DictionaryRawText, expectedLine, StringComparison.Ordinal)
                    && File.Exists(dictFile)
                    && string.Equals(await File.ReadAllTextAsync(dictFile, ct), expectedLine, StringComparison.Ordinal))
                {
                    saved = true;
                    break;
                }
            }

            Assert.True(saved, "Inline table edit did not auto-save to Raw text and Names_*.txt.");

            // Edit inline again and switch immediately to raw mode; pending edit must flush at once.
            vm.FilteredDictionaryEntries[0].Target = "Lâm Hiên (Tức thì)";
            await vm.SetDictionaryModeCommand.ExecuteAsync("raw");
            Assert.Equal("林轩改=Lâm Hiên (Tức thì)", vm.DictionaryRawText);
            Assert.Equal("林轩改=Lâm Hiên (Tức thì)", await File.ReadAllTextAsync(dictFile, ct));
        }

        // Reload into a fresh ViewModel to confirm SQLite persistence.
        using (var factoryReloaded = new SqliteNovelDbContextFactory(_dbPath))
        {
            var vmReloaded = new MainViewModel(
                new EbookImportService(),
                new SqliteBookRepository(factoryReloaded),
                new SqliteChapterRepository(factoryReloaded),
                new SqliteDictionaryRepository(factoryReloaded),
                new SqliteHistoryRepository(factoryReloaded),
                exporter);
            await vmReloaded.LoadLibraryAsync(ct);

            Assert.Single(vmReloaded.ActiveBook!.DictionaryEntries);
            Assert.Equal("林轩改", vmReloaded.ActiveBook.DictionaryEntries[0].Source);
            Assert.Equal("Lâm Hiên (Tức thì)", vmReloaded.ActiveBook.DictionaryEntries[0].Target);
        }
    }

    [Fact]
    public async Task DeleteLastBook_WhenComboBoxClearsActiveBookOnRemove_ClearsWorkspaceCompletely()
    {
        var ct = TestContext.Current.CancellationToken;
        string epubPath = Path.Combine(_tempDir, "delete_me.epub");
        CreateSampleEpub(epubPath);

        var vm = new MainViewModel();
        await vm.ImportEbookCommand.ExecuteAsync(epubPath);
        Assert.Single(vm.Books);
        Assert.NotNull(vm.ActiveBook);
        Assert.Equal(2, vm.TotalChaptersCount);

        // Simulate Avalonia ComboBox TwoWay binding clearing ActiveBook when the selected item is removed.
        vm.Books.CollectionChanged += (_, args) =>
        {
            if (args.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Remove)
                vm.ActiveBook = null;
        };

        var bookToDelete = vm.ActiveBook!;
        vm.RequestDeleteBookCommand.Execute(bookToDelete);
        vm.ConfirmOkCommand.Execute(null);

        // Wait briefly for the fire-and-forget DeleteBookAsync to finish.
        for (int i = 0; i < 20 && vm.Books.Count > 0; i++)
            await Task.Delay(20, ct);

        Assert.Empty(vm.Books);
        Assert.Null(vm.ActiveBook);
        Assert.Null(vm.ActiveChapter);
        Assert.Empty(vm.VisibleTocItems);
        Assert.Empty(vm.ActiveChapters);
        Assert.Equal(0, vm.TotalChaptersCount);
        Assert.Equal(string.Empty, vm.OrigTitle);
        Assert.Equal(string.Empty, vm.TransContent);
    }

    private static void CreateSampleEpub(string path)
    {
        using var stream = File.Create(path);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);

        WriteZipEntry(zip, "mimetype", "application/epub+zip");
        WriteZipEntry(zip, "META-INF/container.xml", """
            <?xml version="1.0" encoding="UTF-8"?>
            <container version="1.0" xmlns="urn:oasis:names:tc:opendocument:xmlns:container">
              <rootfiles><rootfile full-path="OEBPS/content.opf" media-type="application/oebps-package+xml" /></rootfiles>
            </container>
            """);
        WriteZipEntry(zip, "OEBPS/content.opf", """
            <?xml version="1.0" encoding="UTF-8"?>
            <package xmlns="http://www.idpf.org/2007/opf" version="2.0">
              <metadata xmlns:dc="http://purl.org/dc/elements/1.1/">
                <dc:title>Vấn Đạo</dc:title>
                <dc:creator>Tác Giả A</dc:creator>
                <dc:language>vi</dc:language>
              </metadata>
              <manifest>
                <item id="ch1" href="ch1.xhtml" media-type="application/xhtml+xml" />
                <item id="ch2" href="ch2.xhtml" media-type="application/xhtml+xml" />
              </manifest>
              <spine>
                <itemref idref="ch1" />
                <itemref idref="ch2" />
              </spine>
            </package>
            """);
        WriteZipEntry(zip, "OEBPS/ch1.xhtml", "<html><body><h1>Chương 1</h1><p>Nội dung một.</p></body></html>");
        WriteZipEntry(zip, "OEBPS/ch2.xhtml", "<html><body><h1>Chương 2</h1><p>Nội dung hai.</p></body></html>");
    }

    private static void WriteZipEntry(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}
