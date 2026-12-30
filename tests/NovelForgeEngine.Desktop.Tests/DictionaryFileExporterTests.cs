using System.IO.Compression;
using System.Text;
using Microsoft.Data.Sqlite;
using NovelForgeEngine.Desktop.Data;
using NovelForgeEngine.Desktop.Data.Repositories;
using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Dictionary;
using NovelForgeEngine.Desktop.Services.Import;
using NovelForgeEngine.Desktop.ViewModels;

namespace NovelForgeEngine.Desktop.Tests;

public sealed class DictionaryFileExporterTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dictDir;

    public DictionaryFileExporterTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"novelforge-dict-tests-{Guid.NewGuid():N}");
        _dictDir = Path.Combine(_tempDir, "dictionary");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public async Task SyncBookDictionaryAsync_WritesNamesTxtAndDeletesWhenEmpty()
    {
        var ct = TestContext.Current.CancellationToken;
        var exporter = new DictionaryFileExporter(_dictDir);
        DictionaryEntryItem[] entries =
        [
            new("林轩", "Lâm Hiên"),
            new("青山镇", "Trấn Thanh Sơn"),
        ];

        string? path = await exporter.SyncBookDictionaryAsync("b1", "Vấn Đạo: Trường Sinh?", entries, ct);

        Assert.NotNull(path);
        Assert.StartsWith("Names_", Path.GetFileName(path), StringComparison.Ordinal);
        Assert.EndsWith(".txt", path, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(path));
        string text = await File.ReadAllTextAsync(path, Encoding.UTF8, ct);
        Assert.Equal("林轩=Lâm Hiên\n青山镇=Trấn Thanh Sơn", text);

        string? removed = await exporter.SyncBookDictionaryAsync("b1", "Vấn Đạo: Trường Sinh?", [], ct);
        Assert.Null(removed);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task ImportDictionaryFilesAsync_MergesMultipleFilesPersistsSqliteAndExportsTxt()
    {
        var ct = TestContext.Current.CancellationToken;
        string epubPath = Path.Combine(_tempDir, "book.epub");
        CreateSampleEpub(epubPath);

        string dictFile1 = Path.Combine(_tempDir, "Names_1.txt");
        string dictFile2 = Path.Combine(_tempDir, "Names_2.txt");
        await File.WriteAllTextAsync(dictFile1, "林轩=Lâm Hiên\n天剑=Thiên Kiếm", Encoding.UTF8, ct);
        await File.WriteAllTextAsync(dictFile2, "天剑=Thiên Kiếm Mới\n青山=Thanh Sơn", Encoding.UTF8, ct);

        string dbPath = Path.Combine(_tempDir, "novelforge.db");
        var exporter = new DictionaryFileExporter(_dictDir);

        using var factory = new SqliteNovelDbContextFactory(dbPath);
        var vm = new MainViewModel(
            new EbookImportService(),
            new SqliteBookRepository(factory),
            new SqliteChapterRepository(factory),
            new SqliteDictionaryRepository(factory),
            new SqliteHistoryRepository(factory),
            exporter);

        await vm.ImportEbookCommand.ExecuteAsync(epubPath);
        await vm.ImportDictionaryFilesAsync([dictFile1, dictFile2], ct);

        Assert.Equal(3, vm.ActiveBook!.DictionaryEntries.Count);
        Assert.Equal("Lâm Hiên", vm.ActiveBook.DictionaryEntries[0].Target);
        Assert.Equal("Thiên Kiếm Mới", vm.ActiveBook.DictionaryEntries[1].Target);
        Assert.Equal("Thanh Sơn", vm.ActiveBook.DictionaryEntries[2].Target);

        string expectedPath = exporter.GetFilePath(vm.ActiveBook.Id, vm.ActiveBook.Title);
        Assert.True(File.Exists(expectedPath));
        string exported = await File.ReadAllTextAsync(expectedPath, Encoding.UTF8, ct);
        Assert.Equal("林轩=Lâm Hiên\n天剑=Thiên Kiếm Mới\n青山=Thanh Sơn", exported);

        var reloaded = (await new SqliteBookRepository(factory).LoadAllAsync(ct)).Single();
        Assert.Equal(3, reloaded.DictionaryEntries.Count);
    }

    private static void CreateSampleEpub(string path)
    {
        using var stream = File.Create(path);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);

        WriteZipEntry(zip, "mimetype", "application/epub+zip");
        WriteZipEntry(zip, "META-INF/container.xml", """
            <?xml version="1.0" encoding="UTF-8"?>
            <container version="1.0" xmlns="urn:oasis:names:tc:opendocument:xmlns:container">
              <rootfiles><rootfile full-path="content.opf" media-type="application/oebps-package+xml" /></rootfiles>
            </container>
            """);
        WriteZipEntry(zip, "content.opf", """
            <?xml version="1.0" encoding="UTF-8"?>
            <package xmlns="http://www.idpf.org/2007/opf" version="2.0">
              <metadata xmlns:dc="http://purl.org/dc/elements/1.1/">
                <dc:title>Vấn Đạo</dc:title>
                <dc:language>zh</dc:language>
              </metadata>
              <manifest><item id="ch1" href="ch1.xhtml" media-type="application/xhtml+xml" /></manifest>
              <spine><itemref idref="ch1" /></spine>
            </package>
            """);
        WriteZipEntry(zip, "ch1.xhtml", "<html><body><p>林轩</p></body></html>");
    }

    private static void WriteZipEntry(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}
