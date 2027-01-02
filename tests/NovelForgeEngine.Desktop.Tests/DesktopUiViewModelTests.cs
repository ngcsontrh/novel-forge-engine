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
            vm.AddDictionaryEntryCommand.Execute(null);
            await vm.SaveDictionaryCommand.ExecuteAsync(null);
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
        Assert.False(vm.IsDictionaryDirty);

        vm.NewDictSource = "天剑";
        vm.NewDictTarget = "Thiên Kiếm";
        vm.AddDictionaryEntryCommand.Execute(null);

        Assert.Single(vm.ActiveBook.DictionaryEntries);
        Assert.True(vm.IsDictionaryDirty);

        await vm.SetDictionaryModeCommand.ExecuteAsync("raw");
        Assert.True(vm.IsDictionaryRawMode);
        Assert.Contains("天剑=Thiên Kiếm", vm.DictionaryRawText, StringComparison.Ordinal);

        vm.DictionaryRawText = "林轩=Lâm Hiên\n剑道=Kiếm đạo";

        await vm.SetDictionaryModeCommand.ExecuteAsync("table");
        Assert.False(vm.IsDictionaryRawMode);
        Assert.Equal(2, vm.ActiveBook.DictionaryEntries.Count);
        Assert.Equal("2 mục từ điển", vm.DictionaryCountText);
        Assert.True(vm.IsDictionaryDirty);

        var second = vm.FilteredDictionaryEntries[1];
        vm.DeleteDictionaryEntryCommand.Execute(second);
        Assert.Single(vm.FilteredDictionaryEntries);

        await vm.SetDictionaryModeCommand.ExecuteAsync("raw");
        Assert.Equal("林轩=Lâm Hiên", vm.DictionaryRawText);
        Assert.False(ct.IsCancellationRequested);
    }

    [Fact]
    public async Task Dictionary_ManualSaveOnly_DoesNotAutoSaveUntilSaveDictionaryCommand()
    {
        var ct = TestContext.Current.CancellationToken;
        string epubPath = Path.Combine(_tempDir, "dict_manualsave.epub");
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
            vm.AddDictionaryEntryCommand.Execute(null);

            string dictFile = exporter.GetFilePath(vm.ActiveBook!.Id, vm.ActiveBook.Title);
            Assert.True(vm.IsDictionaryDirty);
            Assert.False(File.Exists(dictFile));

            // Save explicitly -> now SQLite and Names_*.txt update.
            await vm.SaveDictionaryCommand.ExecuteAsync(null);
            Assert.False(vm.IsDictionaryDirty);
            Assert.True(File.Exists(dictFile));
            Assert.Equal("林轩=Lâm Hiên", await File.ReadAllTextAsync(dictFile, ct));

            // Edit directly inside 2-column table cells -> must NOT auto-save.
            vm.FilteredDictionaryEntries[0].Source = "林轩改";
            vm.FilteredDictionaryEntries[0].Target = "Lâm Hiên (Mới)";
            Assert.True(vm.IsDictionaryDirty);

            await Task.Delay(650, ct);
            Assert.Equal("林轩=Lâm Hiên", await File.ReadAllTextAsync(dictFile, ct));

            // Edit inline again and switch to raw mode -> raw reflects pending edit, still not saved to disk.
            vm.FilteredDictionaryEntries[0].Target = "Lâm Hiên (Tức thì)";
            await vm.SetDictionaryModeCommand.ExecuteAsync("raw");
            Assert.Equal("林轩改=Lâm Hiên (Tức thì)", vm.DictionaryRawText);
            Assert.Equal("林轩=Lâm Hiên", await File.ReadAllTextAsync(dictFile, ct));

            // Manual SaveDictionaryCommand persists the pending edit.
            await vm.SaveDictionaryCommand.ExecuteAsync(null);
            Assert.False(vm.IsDictionaryDirty);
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

    [Fact]
    public async Task History_SaveEditReopenAndOverwrite_RestoresRealSnapshot()
    {
        var ct = TestContext.Current.CancellationToken;
        string epubPath = Path.Combine(_tempDir, "history_book.epub");
        CreateSampleEpub(epubPath);

        using var factory = new SqliteNovelDbContextFactory(_dbPath);
        var bookRepo = new SqliteBookRepository(factory);
        var chapterRepo = new SqliteChapterRepository(factory);
        var dictRepo = new SqliteDictionaryRepository(factory);
        var historyRepo = new SqliteHistoryRepository(factory);

        var vm = new MainViewModel(
            new EbookImportService(),
            bookRepo,
            chapterRepo,
            dictRepo,
            historyRepo);
        await vm.LoadLibraryAsync(ct);
        await vm.ImportEbookCommand.ExecuteAsync(epubPath);

        // Save edition #1
        vm.MetaTitle = "Vấn Đạo v1";
        vm.TransTitle = "Chương 1 v1";
        vm.TransContent = "Nội dung v1.";
        await vm.SaveChapterCommand.ExecuteAsync(null);
        vm.NewDictSource = "林轩";
        vm.NewDictTarget = "Lâm Hiên v1";
        vm.AddDictionaryEntryCommand.Execute(null);
        await vm.SaveDictionaryCommand.ExecuteAsync(null);
        await vm.SaveEditionCommand.ExecuteAsync(null);
        Assert.Single(vm.HistoryEntries);
        var snap1 = vm.HistoryEntries[0];

        // Modify book to v2
        vm.MetaTitle = "Vấn Đạo v2";
        vm.TransTitle = "Chương 1 v2";
        vm.TransContent = "Nội dung v2 đã đổi.";
        await vm.SaveChapterCommand.ExecuteAsync(null);
        vm.DeleteDictionaryEntryCommand.Execute(vm.ActiveBook!.DictionaryEntries[0]);
        Assert.Equal("Vấn Đạo v2", vm.ActiveBook.Title);
        Assert.Empty(vm.ActiveBook.DictionaryEntries);

        // Reopen snapshot #1 -> restores metadata, chapter content, and dictionary in memory & SQLite
        // while preserving OrigContent even though it is omitted from the Zstd snapshot payload.
        await vm.OpenHistoryCommand.ExecuteAsync(snap1);
        Assert.Equal(NavPage.Workspace, vm.SelectedPage);
        Assert.Equal("Vấn Đạo v1", vm.ActiveBook.Title);
        Assert.Equal("Chương 1 v1", vm.ActiveChapter?.TransTitle);
        Assert.Equal("Nội dung v1.", vm.ActiveChapter?.TransContent);
        Assert.Equal("Nội dung một.", vm.ActiveChapter?.OrigContent);
        Assert.Single(vm.ActiveBook.DictionaryEntries);
        Assert.Equal("Lâm Hiên v1", vm.ActiveBook.DictionaryEntries[0].Target);

        var reloadedFromDb = (await bookRepo.LoadAllAsync(ct)).Single();
        Assert.Equal("Vấn Đạo v1", reloadedFromDb.Title);
        Assert.Equal("Nội dung v1.", reloadedFromDb.Chapters[0].TransContent);
        Assert.Equal("Nội dung một.", reloadedFromDb.Chapters[0].OrigContent);

        // Edit to v3 and overwrite snapshot #1
        vm.MetaTitle = "Vấn Đạo v3";
        vm.TransContent = "Nội dung v3.";
        await vm.SaveChapterCommand.ExecuteAsync(null);
        vm.RequestOverwriteHistoryCommand.Execute(snap1);
        vm.ConfirmOkCommand.Execute(null);
        for (int i = 0; i < 30 && !vm.HistoryEntries[0].Title.StartsWith("Vấn Đạo v3", StringComparison.Ordinal); i++)
            await Task.Delay(25, ct);
        Assert.StartsWith("Vấn Đạo v3", vm.HistoryEntries[0].Title, StringComparison.Ordinal);

        // Delete the book from library, then reopen overwritten snapshot #1 -> recreates book with v3 content
        string deletedBookId = vm.ActiveBook.Id;
        vm.RequestDeleteBookCommand.Execute(vm.ActiveBook);
        vm.ConfirmOkCommand.Execute(null);
        for (int i = 0; i < 30 && vm.Books.Count > 0; i++)
            await Task.Delay(25, ct);
        Assert.Empty(vm.Books);

        await vm.OpenHistoryCommand.ExecuteAsync(vm.HistoryEntries[0]);
        Assert.Single(vm.Books);
        Assert.Equal(deletedBookId, vm.ActiveBook?.Id);
        Assert.Equal("Vấn Đạo v3", vm.ActiveBook?.Title);
        Assert.Equal("Nội dung v3.", vm.ActiveChapter?.TransContent);
    }

    [Fact]
    public void Localization_SwitchingLanguage_UpdatesLocAndDynamicStrings()
    {
        var vm = new MainViewModel();

        // Default Vietnamese (Strings.resx)
        Assert.Equal("Thư viện", vm.Loc.NavImport);
        Assert.Equal("Tối", vm.ThemeToggleLabel);
        Assert.Equal("Đã lưu cục bộ", vm.EditionStateText);
        Assert.Equal("Engine: Chưa kết nối", vm.StatusBarEngineText);
        Assert.Equal("Không nhúng", vm.ExportCoverSummary);
        Assert.Equal("Chưa cài", vm.ModelCatalog[0].StatusLabel);
        Assert.Equal("Cài đặt ứng dụng", vm.Loc.SettingsPageTitle);
        Assert.Equal("Chia thành 3 tập (quyển)", vm.Loc.FormatVolumesCount(3));
        Assert.Contains("SQLite", vm.Loc.HistoryPageSubtitle, StringComparison.Ordinal);
        Assert.DoesNotContain("IndexedDB", vm.Loc.HistoryPageSubtitle, StringComparison.OrdinalIgnoreCase);

        // Switch to English (Strings.en.resx satellite assembly)
        vm.SelectedLanguageIndex = 1;
        Assert.Equal("Library", vm.Loc.NavImport);
        Assert.Equal("Dark", vm.ThemeToggleLabel);
        Assert.Equal("Saved locally", vm.EditionStateText);
        Assert.Equal("Engine: Disconnected", vm.StatusBarEngineText);
        Assert.Equal("None", vm.ExportCoverSummary);
        Assert.Equal("Not installed", vm.ModelCatalog[0].StatusLabel);
        Assert.Equal("Download", vm.ModelCatalog[0].ActionLabel);
        Assert.Equal("Application Settings", vm.Loc.SettingsPageTitle);
        Assert.Equal("Split into 3 volumes", vm.Loc.FormatVolumesCount(3));
        Assert.Contains("SQLite", vm.Loc.HistoryPageSubtitle, StringComparison.Ordinal);
        Assert.DoesNotContain("bản mẫu", vm.ToastMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("English", vm.ToastMessage, StringComparison.Ordinal);

        // Switch to Simplified Chinese (Strings.zh-Hans.resx satellite assembly)
        vm.SelectedLanguageIndex = 2;
        Assert.Equal("书库", vm.Loc.NavImport);
        Assert.Equal("深色", vm.ThemeToggleLabel);
        Assert.Equal("已本地保存", vm.EditionStateText);
        Assert.Equal("引擎：未连接", vm.StatusBarEngineText);
        Assert.Equal("不嵌入", vm.ExportCoverSummary);
        Assert.Equal("未安装", vm.ModelCatalog[0].StatusLabel);
        Assert.Equal("下载", vm.ModelCatalog[0].ActionLabel);
        Assert.Equal("应用设置", vm.Loc.SettingsPageTitle);
        Assert.Equal("分为 3 卷", vm.Loc.FormatVolumesCount(3));
        Assert.Contains("SQLite", vm.Loc.HistoryPageSubtitle, StringComparison.Ordinal);
        Assert.Contains("简体中文", vm.ToastMessage, StringComparison.Ordinal);

        // Switch back to Vietnamese
        vm.SelectedLanguageIndex = 0;
        Assert.Equal("Thư viện", vm.Loc.NavImport);
        Assert.Equal("Tối", vm.ThemeToggleLabel);
        Assert.Equal("Chưa cài", vm.ModelCatalog[0].StatusLabel);
        Assert.Equal("Tải về", vm.ModelCatalog[0].ActionLabel);
    }

    [Fact]
    public async Task EditorLanguageBadges_AndBookLanguageLocalization_UpdateDynamically()
    {
        string epubPath = Path.Combine(_tempDir, "badge_test.epub");
        CreateSampleEpub(epubPath);

        var vm = new MainViewModel();
        Assert.Equal("ZH", vm.OrigLangBadgeText);
        Assert.Equal("EDIT / VI", vm.EditLangBadgeText);

        vm.SelectedSrcLangIndex = 1;
        vm.SelectedTgtLangIndex = 2;
        Assert.Equal("EN", vm.OrigLangBadgeText);
        Assert.Equal("EDIT / ZH", vm.EditLangBadgeText);

        vm.SelectedSrcLangIndex = 2;
        vm.SelectedTgtLangIndex = 1;
        Assert.Equal("VI", vm.OrigLangBadgeText);
        Assert.Equal("EDIT / EN", vm.EditLangBadgeText);

        // Localized book language label & dictionary validation toast
        await vm.ImportEbookCommand.ExecuteAsync(epubPath);
        Assert.Equal("Ngôn ngữ sách", vm.Loc.BookLanguageLabel);

        vm.SelectedLanguageIndex = 1;
        Assert.Equal("Book language", vm.Loc.BookLanguageLabel);
        vm.AddDictionaryEntryCommand.Execute(null);
        Assert.Equal("Please enter a source term.", vm.ToastMessage);

        vm.SelectedLanguageIndex = 2;
        Assert.Equal("书籍语言", vm.Loc.BookLanguageLabel);
        vm.AddDictionaryEntryCommand.Execute(null);
        Assert.Equal("请输入源词 (source)。", vm.ToastMessage);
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
