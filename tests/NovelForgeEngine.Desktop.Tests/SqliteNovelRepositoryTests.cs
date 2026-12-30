using System.Collections.ObjectModel;
using Microsoft.Data.Sqlite;
using NovelForgeEngine.Desktop.Data;
using NovelForgeEngine.Desktop.Data.Repositories;
using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Tests;

public sealed class SqliteNovelRepositoryTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dbPath;
    private readonly SqliteNovelDbContextFactory _factory;
    private readonly SqliteBookRepository _books;
    private readonly SqliteChapterRepository _chapters;
    private readonly SqliteDictionaryRepository _dictionary;
    private readonly SqliteHistoryRepository _history;

    public SqliteNovelRepositoryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"novelforge-sqlite-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "test.db");
        _factory = new SqliteNovelDbContextFactory(_dbPath);
        _books = new SqliteBookRepository(_factory);
        _chapters = new SqliteChapterRepository(_factory);
        _dictionary = new SqliteDictionaryRepository(_factory);
        _history = new SqliteHistoryRepository(_factory);
    }

    public void Dispose()
    {
        _factory.Dispose();
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public void GetDefaultDatabasePath_ResolvesInsideAppBaseDirectory()
    {
        string expected = Path.Combine(AppContext.BaseDirectory, "data", "novelforge.db");
        string actual = NovelForgeDbPath.GetDefaultDatabasePath();

        Assert.Equal(expected, actual);
        Assert.True(Directory.Exists(Path.GetDirectoryName(actual)));
    }

    [Fact]
    public async Task SaveAndLoadAllBooks_PersistsMetadataVolumesChaptersDictionaryAndCover()
    {
        var ct = TestContext.Current.CancellationToken;
        var book = CreateSampleBook("b1", "Vấn Đạo", coverBytes: [1, 2, 3, 4]);

        await _books.SaveAsync(book, ct);
        var loaded = await _books.LoadAllAsync(ct);

        Assert.Single(loaded);
        var reloaded = loaded[0];
        Assert.Equal("b1", reloaded.Id);
        Assert.Equal("Vấn Đạo", reloaded.Title);
        Assert.Equal("Tác Giả A", reloaded.Author);
        Assert.Equal("zh", reloaded.Language);
        Assert.Equal("Tiên hiệp, Kiếm hiệp", reloaded.Tags);
        Assert.Equal("Mô tả truyện.", reloaded.Description);
        Assert.Equal("van_dao.epub", reloaded.SourceFile);
        Assert.True(reloaded.HasCover);
        Assert.Equal([1, 2, 3, 4], reloaded.CoverBytes);
        Assert.Equal(600, reloaded.CoverWidth);
        Assert.Equal(800, reloaded.CoverHeight);
        Assert.Equal("600×800", reloaded.CoverDimLabel);
        Assert.Single(reloaded.Volumes);
        Assert.Equal(2, reloaded.Chapters.Count);
        Assert.Equal("c1", reloaded.ActiveChapterId);
        Assert.Single(reloaded.DictionaryEntries);
        Assert.Equal("林轩", reloaded.DictionaryEntries[0].Source);
        Assert.Equal("Lâm Hiên", reloaded.DictionaryEntries[0].Target);
    }

    [Fact]
    public async Task SaveChapter_UpdatesChapterContentAndStatusInSqlite()
    {
        var ct = TestContext.Current.CancellationToken;
        var book = CreateSampleBook("b2", "Kiếm Lai");
        await _books.SaveAsync(book, ct);

        var chapter = book.Chapters[0];
        chapter.TransTitle = "Chương 1: Đã chỉnh sửa";
        chapter.TransContent = "Nội dung tiếng Việt đã lưu.";
        chapter.Status = ChapterStatus.Edited;

        await _chapters.SaveAsync(book.Id, chapter, updatedTimestamp: 2000, ct);
        var reloaded = (await _books.LoadAllAsync(ct)).Single();

        Assert.Equal("Chương 1: Đã chỉnh sửa", reloaded.Chapters[0].TransTitle);
        Assert.Equal("Nội dung tiếng Việt đã lưu.", reloaded.Chapters[0].TransContent);
        Assert.Equal(ChapterStatus.Edited, reloaded.Chapters[0].Status);
        Assert.Equal(2000, reloaded.UpdatedTimestamp);
    }

    [Fact]
    public async Task DeleteChapter_RemovesChapterAndUpdatesActiveChapterId()
    {
        var ct = TestContext.Current.CancellationToken;
        var book = CreateSampleBook("b3", "Mục Thần Ký");
        await _books.SaveAsync(book, ct);

        await _chapters.DeleteAsync(book.Id, "c1", activeChapterId: "c2", updatedTimestamp: 3000, ct);
        var reloaded = (await _books.LoadAllAsync(ct)).Single();

        Assert.Single(reloaded.Chapters);
        Assert.Equal("c2", reloaded.Chapters[0].Id);
        Assert.Equal("c2", reloaded.ActiveChapterId);
    }

    [Fact]
    public async Task DeleteManyChapters_RemovesSelectedBatchAndUpdatesActiveChapterId()
    {
        var ct = TestContext.Current.CancellationToken;
        var book = CreateSampleBook("b3b", "Đại Chúa Tể");
        book.Chapters.Add(new ChapterItem("c3", "v1", true, ChapterStatus.Untranslated, "第三章", "内容三", "Chương 3", "Nội dung ba"));
        await _books.SaveAsync(book, ct);

        await _chapters.DeleteManyAsync(book.Id, ["c1", "c3"], activeChapterId: "c2", updatedTimestamp: 3500, ct);
        var reloaded = (await _books.LoadAllAsync(ct)).Single();

        Assert.Single(reloaded.Chapters);
        Assert.Equal("c2", reloaded.Chapters[0].Id);
        Assert.Equal("c2", reloaded.ActiveChapterId);
        Assert.Equal(3500, reloaded.UpdatedTimestamp);
    }

    [Fact]
    public async Task SaveDictionary_ReplacesEntriesInSqlite()
    {
        var ct = TestContext.Current.CancellationToken;
        var book = CreateSampleBook("b4", "Phàm Nhân");
        await _books.SaveAsync(book, ct);

        DictionaryEntryItem[] next =
        [
            new("韩立", "Hàn Lập"),
            new("掌天瓶", "Chưởng Thiên Bình"),
        ];

        await _dictionary.SaveAllAsync(book.Id, next, updatedTimestamp: 4000, ct);
        var reloaded = (await _books.LoadAllAsync(ct)).Single();

        Assert.Equal(2, reloaded.DictionaryEntries.Count);
        Assert.Equal("韩立", reloaded.DictionaryEntries[0].Source);
        Assert.Equal("Chưởng Thiên Bình", reloaded.DictionaryEntries[1].Target);
    }

    [Fact]
    public async Task HistoryEntries_AddUpdateDelete_PersistsInSqlite()
    {
        var ct = TestContext.Current.CancellationToken;
        var book = CreateSampleBook("b5", "Già Thiên");
        await _books.SaveAsync(book, ct);

        var entry = new HistoryEntry("h1", "Già Thiên — Bản 1", "EPUB", 2, "30/12/2026 10:00", book.Id);
        byte[] snap1 = [1, 2, 3];
        byte[] snap2 = [4, 5, 6, 7];
        await _history.AddAsync(book.Id, entry, createdTimestamp: 100, snapshotData: snap1, ct);

        var loaded = await _history.LoadAllAsync(ct);
        Assert.Single(loaded);
        Assert.Equal("Già Thiên — Bản 1", loaded[0].Title);
        Assert.Equal(book.Id, loaded[0].BookId);
        Assert.Equal(snap1, await _history.LoadSnapshotAsync("h1", ct));

        await _history.UpdateAsync("h1", "Già Thiên — Bản 2", 5, updatedTimestamp: 200, bookId: book.Id, snapshotData: snap2, ct);
        loaded = await _history.LoadAllAsync(ct);
        Assert.Equal("Già Thiên — Bản 2", loaded[0].Title);
        Assert.Equal(5, loaded[0].Chapters);
        Assert.Equal(snap2, await _history.LoadSnapshotAsync("h1", ct));

        await _history.DeleteAsync("h1", ct);
        Assert.Empty(await _history.LoadAllAsync(ct));
        Assert.Null(await _history.LoadSnapshotAsync("h1", ct));
    }

    [Fact]
    public async Task DeleteBook_CascadesVolumesChaptersAndDictionary()
    {
        var ct = TestContext.Current.CancellationToken;
        var book = CreateSampleBook("b6", "Thế Giới Hoàn Mỹ");
        await _books.SaveAsync(book, ct);

        await _books.DeleteAsync(book.Id, ct);

        Assert.Empty(await _books.LoadAllAsync(ct));
    }

    private static BookProject CreateSampleBook(string id, string title, byte[]? coverBytes = null)
    {
        var vol = new VolumeItem("v1", "Nội dung", isExpanded: true);
        var ch1 = new ChapterItem("c1", "v1", true, ChapterStatus.Untranslated, "第一章", "内容一", "第一章", "内容一");
        var ch2 = new ChapterItem("c2", "v1", true, ChapterStatus.Translated, "第二章", "内容二", "Chương 2", "Nội dung hai");

        return new BookProject(
            id: id,
            title: title,
            author: "Tác Giả A",
            language: "zh",
            tags: "Tiên hiệp, Kiếm hiệp",
            description: "Mô tả truyện.",
            sourceFile: "van_dao.epub",
            updatedDisplay: "30/12/2026 12:00",
            updatedTimestamp: 1000,
            displayChapterCount: 2,
            hasCover: coverBytes is { Length: > 0 },
            coverBitmap: null,
            volumes: new ObservableCollection<VolumeItem>([vol]),
            chapters: new ObservableCollection<ChapterItem>([ch1, ch2]),
            activeChapterId: "c1",
            dictionaryEntries: [new DictionaryEntryItem("林轩", "Lâm Hiên")],
            coverBytes: coverBytes,
            coverWidth: coverBytes is { Length: > 0 } ? 600 : 0,
            coverHeight: coverBytes is { Length: > 0 } ? 800 : 0);
    }
}
