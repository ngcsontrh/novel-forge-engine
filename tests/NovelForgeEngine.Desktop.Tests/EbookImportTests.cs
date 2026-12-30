using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Import;
using NovelForgeEngine.Desktop.ViewModels;

namespace NovelForgeEngine.Desktop.Tests;

public sealed class EbookImportTests : IDisposable
{
    private static readonly byte[] SamplePngCover =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0A, 0x49, 0x44, 0x41,
        0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
        0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00,
        0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE,
        0x42, 0x60, 0x82,
    ];

    private readonly string _tempDir;

    public EbookImportTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"novelforge-import-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public void HtmlToPlainTextConverter_StripsMarkupScriptsStylesAndImages()
    {
        const string html = """
            <html>
              <head>
                <title>Test Book</title>
                <style>.x { color: red; }</style>
              </head>
              <body>
                <!-- comment to remove -->
                <script>alert('hidden')</script>
                <iframe src="https://example.com">fallback</iframe>
                <canvas>canvas text</canvas>
                <template><p>template text</p></template>
                <svg><path d="M0 0h10" /></svg>
                <h1>Chương 1: Khởi đầu</h1>
                <p>Đoạn một &amp; <b>chữ đậm</b>.<img src="cover.jpg" alt="cover" /></p>
                <p>Dòng A<br/>Dòng B</p>
              </body>
            </html>
            """;

        string plain = HtmlToPlainTextConverter.Convert(html);

        Assert.DoesNotContain("<", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("alert", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("fallback", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("canvas text", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("template text", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("color: red", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("cover.jpg", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("comment", plain, StringComparison.Ordinal);
        Assert.Contains("Chương 1: Khởi đầu", plain, StringComparison.Ordinal);
        Assert.Contains("Đoạn một & chữ đậm.", plain, StringComparison.Ordinal);
        Assert.Contains("Dòng A\nDòng B", plain, StringComparison.Ordinal);
        Assert.Equal("Chương 1: Khởi đầu", HtmlToPlainTextConverter.ExtractFirstHeading(html));
        Assert.Equal("Test Book", HtmlToPlainTextConverter.ExtractHtmlTitle(html));
    }

    [Fact]
    public void ChapterTextSplitter_SplitsVietnameseChineseAndEnglishHeadings()
    {
        const string viText = """
            Quyển 1: Thanh Vân
            Chương 1: Nhập môn
            Nội dung chương một.
            Chương 2: Luyện kiếm
            Nội dung chương hai.
            Quyển 2: Phong Ba
            Chương 3: Xuất sơn
            Nội dung chương ba.
            """;

        var viVolumes = ChapterTextSplitter.Split(viText);
        Assert.Equal(2, viVolumes.Count);
        Assert.Equal("Quyển 1: Thanh Vân", viVolumes[0].Name);
        Assert.Equal(2, viVolumes[0].Chapters.Count);
        Assert.Equal("Chương 1: Nhập môn", viVolumes[0].Chapters[0].Title);
        Assert.Equal("Nội dung chương một.", viVolumes[0].Chapters[0].Content);
        Assert.Equal("Quyển 2: Phong Ba", viVolumes[1].Name);
        Assert.Single(viVolumes[1].Chapters);

        const string zhText = """
            第一卷 灵界篇
            第一章 少年林轩
            林轩踏入古殿之中。
            第二章 古剑
            古剑发出轻鸣。
            """;

        var zhVolumes = ChapterTextSplitter.Split(zhText);
        Assert.Single(zhVolumes);
        Assert.Equal("第一卷 灵界篇", zhVolumes[0].Name);
        Assert.Equal(2, zhVolumes[0].Chapters.Count);
        Assert.Equal("zh", ChapterTextSplitter.NormalizeLanguage(null, zhText));

        const string plainText = "Chỉ có một đoạn văn bản đơn giản không có tiêu đề chương.";
        var fallbackVolumes = ChapterTextSplitter.Split(plainText, "Mặc định");
        Assert.Single(fallbackVolumes);
        Assert.Single(fallbackVolumes[0].Chapters);
        Assert.Equal("Mặc định", fallbackVolumes[0].Chapters[0].Title);
        Assert.Equal("vi", ChapterTextSplitter.NormalizeLanguage("vi-VN", plainText));
        Assert.Equal("en", ChapterTextSplitter.NormalizeLanguage("en-US", "Hello world"));
    }

    [Fact]
    public void MobiEbookImporter_ParseRawmlHtml_SplitsPageBreaksAndStripsTags()
    {
        const string rawml = """
            <html><body>
              <h1>Chương 1: Gió nổi</h1>
              <p>Đoạn mở đầu có ảnh.<img src="recindex:00001" /></p>
              <mbp:pagebreak/>
              <h2>Chương 2: Mây tan</h2>
              <p>Dòng một<br/>Dòng hai</p>
            </body></html>
            """;

        var volumes = MobiEbookImporter.ParseRawmlHtml(rawml, "Fallback");

        Assert.Single(volumes);
        Assert.Equal(2, volumes[0].Chapters.Count);
        Assert.Equal("Chương 1: Gió nổi", volumes[0].Chapters[0].Title);
        Assert.Equal("Đoạn mở đầu có ảnh.", volumes[0].Chapters[0].Content);
        Assert.Equal("Chương 2: Mây tan", volumes[0].Chapters[1].Title);
        Assert.Equal("Dòng một\nDòng hai", volumes[0].Chapters[1].Content);
    }

    [Fact]
    public async Task MobiEbookImporter_LoadsRealMobiViaOxyMobiAndHandlesErrors()
    {
        var ct = TestContext.Current.CancellationToken;
        string mobiPath = Path.Combine(_tempDir, "sample.mobi");
        const string html = "<html><body><h1>Chương 1: Khởi đầu</h1><p>Xin chào từ MOBI.<img src=\"cover.jpg\"/></p><mbp:pagebreak/><h2>Chương 2: Tiếp nối</h2><p>Đoạn hai.</p></body></html>";
        byte[] mobiBytes = BuildMinimalMobi(
            title: "Kiếm Đạo",
            author: "Vô Danh",
            descriptionHtml: "<p>Mô tả truyện</p>",
            rawmlHtml: html);
        await File.WriteAllBytesAsync(mobiPath, mobiBytes, ct);

        var importer = new MobiEbookImporter();
        var ebook = await importer.ImportAsync(mobiPath, ct);

        Assert.Equal("Kiếm Đạo", ebook.Title);
        Assert.Equal("Vô Danh", ebook.Author);
        Assert.Equal(string.Empty, ebook.Tags);
        Assert.Equal("Mô tả truyện", ebook.Description);
        Assert.Equal("sample.mobi", ebook.SourceFileName);
        Assert.Equal(SamplePngCover, ebook.CoverBytes);
        Assert.Single(ebook.Volumes);
        Assert.Equal("Nội dung", ebook.Volumes[0].Name);
        Assert.Equal(2, ebook.Volumes[0].Chapters.Count);
        Assert.Equal("Chương 1: Khởi đầu", ebook.Volumes[0].Chapters[0].Title);
        Assert.Equal("Xin chào từ MOBI.", ebook.Volumes[0].Chapters[0].Content);
        Assert.Equal("Chương 2: Tiếp nối", ebook.Volumes[0].Chapters[1].Title);
        Assert.Equal("Đoạn hai.", ebook.Volumes[0].Chapters[1].Content);

        string corruptPath = Path.Combine(_tempDir, "corrupt.mobi");
        await File.WriteAllTextAsync(corruptPath, "not a valid mobi file", ct);
        await Assert.ThrowsAsync<EbookImportException>(() => importer.ImportAsync(corruptPath, ct));

        string missingPath = Path.Combine(_tempDir, "does-not-exist.mobi");
        await Assert.ThrowsAsync<EbookImportException>(() => importer.ImportAsync(missingPath, ct));
    }

    [Fact]
    public async Task EpubEbookImporter_ExtractsMetadataTocAndPlainTextOnly()
    {
        string epubPath = Path.Combine(_tempDir, "sample.epub");
        CreateSampleEpub(epubPath);

        var importer = new EpubEbookImporter();
        var ebook = await importer.ImportAsync(epubPath, TestContext.Current.CancellationToken);

        Assert.Equal("Vấn Đạo", ebook.Title);
        Assert.Equal("Tác Giả A", ebook.Author);
        Assert.Equal("vi", ebook.Language);
        Assert.Equal("Tiên Hiệp, Huyền Huyễn", ebook.Tags);
        Assert.Equal("Giới thiệu truyện.", ebook.Description);
        Assert.Equal(SamplePngCover, ebook.CoverBytes);
        Assert.Single(ebook.Volumes);
        Assert.Equal("Nội dung", ebook.Volumes[0].Name);
        Assert.Equal(2, ebook.Volumes[0].Chapters.Count);
        Assert.Equal("Chương 1: Khởi hành", ebook.Volumes[0].Chapters[0].Title);
        Assert.Equal("Nội dung một.", ebook.Volumes[0].Chapters[0].Content);
        Assert.Equal("Chương 2: Hội ngộ", ebook.Volumes[0].Chapters[1].Title);
        Assert.Equal("Nội dung hai.", ebook.Volumes[0].Chapters[1].Content);
    }

    [Fact]
    public async Task EpubEbookImporter_WhenAuthorOmitted_ReturnsEmptyAuthorAndRejectsInvalidMimeType()
    {
        var ct = TestContext.Current.CancellationToken;
        string noAuthorPath = Path.Combine(_tempDir, "no-author.epub");
        using (var stream = File.Create(noAuthorPath))
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
        {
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
                    <dc:title>Không Tác Giả</dc:title>
                  </metadata>
                  <manifest><item id="ch1" href="ch1.xhtml" media-type="application/xhtml+xml" /></manifest>
                  <spine><itemref idref="ch1" /></spine>
                </package>
                """);
            WriteZipEntry(zip, "ch1.xhtml", "<html><body><p>Nội dung.</p></body></html>");
        }

        var importer = new EpubEbookImporter();
        var ebook = await importer.ImportAsync(noAuthorPath, ct);
        Assert.Equal(string.Empty, ebook.Author);
        Assert.Equal(string.Empty, ebook.Tags);

        string badMimePath = Path.Combine(_tempDir, "bad-mime.epub");
        using (var stream = File.Create(badMimePath))
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            WriteZipEntry(zip, "mimetype", "application/zip");
        }

        var ex = await Assert.ThrowsAsync<EbookImportException>(() => importer.ImportAsync(badMimePath, ct));
        Assert.Contains("không phải EPUB hợp lệ", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ServiceCollection_ResolvesEbookImportServiceWithAllFormats()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEbookFormatImporter, MobiEbookImporter>();
        services.AddSingleton<IEbookFormatImporter, EpubEbookImporter>();
        services.AddSingleton<IEbookImportService, EbookImportService>();

        using var provider = services.BuildServiceProvider();
        var importService = provider.GetRequiredService<IEbookImportService>();

        Assert.True(importService.CanImport("book.epub"));
        Assert.True(importService.CanImport("book.mobi"));
        Assert.True(importService.CanImport("book.azw3"));
        Assert.True(importService.CanImport("book.azw"));
        Assert.True(importService.CanImport("book.prc"));
        Assert.False(importService.CanImport("notes.txt"));
        Assert.Equal(5, importService.SupportedExtensions.Count);
    }

    [Fact]
    public async Task MainViewModel_ImportEbookCommand_ImportsTextOnlyAndHandlesUnsupportedExtension()
    {
        var ct = TestContext.Current.CancellationToken;
        string epubPath = Path.Combine(_tempDir, "imported.epub");
        CreateSampleEpub(epubPath);

        string mobiPath = Path.Combine(_tempDir, "imported.mobi");
        byte[] mobiBytes = BuildMinimalMobi(
            title: "Kiếm Đạo",
            author: "Vô Danh",
            descriptionHtml: "<p>Mô tả</p>",
            rawmlHtml: "<html><body><h1>Chương 1: Thử nghiệm</h1><p>Nội dung MOBI.</p></body></html>");
        await File.WriteAllBytesAsync(mobiPath, mobiBytes, ct);

        string unsupportedPath = Path.Combine(_tempDir, "notes.txt");
        await File.WriteAllTextAsync(unsupportedPath, "plain text", ct);

        var vm = new MainViewModel();
        int initialCount = vm.Books.Count;

        await vm.ImportEbookCommand.ExecuteAsync(epubPath);

        Assert.Equal(initialCount + 1, vm.Books.Count);
        Assert.Same(vm.Books[0], vm.ActiveBook);
        Assert.True(vm.ActiveBook!.HasCover);
        Assert.Equal(SamplePngCover, vm.ActiveBook.CoverBytes);
        Assert.False(vm.IsDirty);
        Assert.Equal("Vấn Đạo (EPUB)", vm.TitleBarBookText);
        Assert.Equal(vm.ActiveBook.Chapters[0].OrigContent, vm.ActiveBook.Chapters[0].TransContent);
        Assert.Equal(ChapterStatus.Untranslated, vm.ActiveBook.Chapters[0].Status);

        await vm.ImportEbookCommand.ExecuteAsync(mobiPath);
        Assert.Equal(initialCount + 2, vm.Books.Count);
        Assert.True(vm.ActiveBook!.HasCover);
        Assert.Equal(SamplePngCover, vm.ActiveBook.CoverBytes);
        Assert.Equal("Kiếm Đạo (MOBI)", vm.TitleBarBookText);

        await vm.ImportEbookCommand.ExecuteAsync(unsupportedPath);
        Assert.Equal(initialCount + 2, vm.Books.Count);
        Assert.Contains("chưa được hỗ trợ", vm.StatusText, StringComparison.Ordinal);
        Assert.Contains("Không thể nhập ebook", vm.ToastMessage, StringComparison.Ordinal);
    }

    private static void CreateSampleEpub(string path)
    {
        using var stream = File.Create(path);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);

        WriteZipEntry(zip, "mimetype", "application/epub+zip");
        WriteZipEntry(zip, "META-INF/container.xml", """
            <?xml version="1.0" encoding="UTF-8"?>
            <container version="1.0" xmlns="urn:oasis:names:tc:opendocument:xmlns:container">
              <rootfiles>
                <rootfile full-path="OEBPS/content.opf" media-type="application/oebps-package+xml" />
              </rootfiles>
            </container>
            """);
        WriteZipEntry(zip, "OEBPS/content.opf", """
            <?xml version="1.0" encoding="UTF-8"?>
            <package xmlns="http://www.idpf.org/2007/opf" version="2.0">
              <metadata xmlns:dc="http://purl.org/dc/elements/1.1/">
                <dc:title>Vấn Đạo</dc:title>
                <dc:creator>Tác Giả A</dc:creator>
                <dc:language>vi</dc:language>
                <dc:subject>Tiên Hiệp</dc:subject>
                <dc:subject>Huyền Huyễn</dc:subject>
                <dc:description>&lt;p&gt;Giới thiệu truyện.&lt;/p&gt;</dc:description>
              </metadata>
              <manifest>
                <item id="ncx" href="toc.ncx" media-type="application/x-dtbncx+xml" />
                <item id="cover-img" href="cover.png" media-type="image/png" properties="cover-image" />
                <item id="cover" href="cover.xhtml" media-type="application/xhtml+xml" />
                <item id="ch1" href="ch1.xhtml" media-type="application/xhtml+xml" />
                <item id="ch2" href="ch2.xhtml" media-type="application/xhtml+xml" />
              </manifest>
              <spine toc="ncx">
                <itemref idref="cover" />
                <itemref idref="ch1" />
                <itemref idref="ch2" />
              </spine>
            </package>
            """);
        WriteZipEntry(zip, "OEBPS/toc.ncx", """
            <?xml version="1.0" encoding="UTF-8"?>
            <ncx xmlns="http://www.daisy.org/z3986/2005/ncx/" version="2005-1">
              <navMap>
                <navPoint id="n1"><navLabel><text>Chương 1: Khởi hành</text></navLabel><content src="ch1.xhtml" /></navPoint>
                <navPoint id="n2"><navLabel><text>Chương 2: Hội ngộ</text></navLabel><content src="ch2.xhtml" /></navPoint>
              </navMap>
            </ncx>
            """);
        WriteZipEntry(zip, "OEBPS/cover.xhtml", """
            <html><body><img src="cover.jpg" alt="cover" /></body></html>
            """);
        WriteZipEntry(zip, "OEBPS/ch1.xhtml", """
            <html><head><style>p{color:black}</style></head><body><h1>Chương 1: Khởi hành</h1><p>Nội dung một.<img src="fig.png" /></p></body></html>
            """);
        WriteZipEntry(zip, "OEBPS/ch2.xhtml", """
            <html><body><p>Nội dung hai.</p></body></html>
            """);
        var coverEntry = zip.CreateEntry("OEBPS/cover.png");
        using var coverStream = coverEntry.Open();
        coverStream.Write(SamplePngCover);
    }

    private static byte[] BuildMinimalMobi(string title, string author, string descriptionHtml, string rawmlHtml)
    {
        byte[] textBytes = Encoding.UTF8.GetBytes(rawmlHtml);
        byte[] titleBytes = Encoding.UTF8.GetBytes(title);
        byte[] authorBytes = Encoding.UTF8.GetBytes(author);
        byte[] descBytes = Encoding.UTF8.GetBytes(descriptionHtml);

        static byte[] MakeExthRecord(uint tag, byte[] data)
        {
            byte[] record = new byte[8 + data.Length];
            BinaryPrimitives.WriteUInt32BigEndian(record.AsSpan(0, 4), tag);
            BinaryPrimitives.WriteUInt32BigEndian(record.AsSpan(4, 4), (uint)record.Length);
            data.CopyTo(record, 8);
            return record;
        }

        byte[] coverOffsetBytes = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(coverOffsetBytes, 0);

        byte[][] exthRecords =
        [
            MakeExthRecord(100, authorBytes),
            MakeExthRecord(103, descBytes),
            MakeExthRecord(201, coverOffsetBytes),
            MakeExthRecord(503, titleBytes),
        ];

        int exthTotal = 12 + exthRecords.Sum(r => r.Length);
        int exthPadded = (exthTotal + 3) & ~3;
        byte[] exth = new byte[exthPadded];
        Encoding.ASCII.GetBytes("EXTH").CopyTo(exth, 0);
        BinaryPrimitives.WriteUInt32BigEndian(exth.AsSpan(4, 4), (uint)exthTotal);
        BinaryPrimitives.WriteUInt32BigEndian(exth.AsSpan(8, 4), (uint)exthRecords.Length);
        int offset = 12;
        foreach (byte[] rec in exthRecords)
        {
            rec.CopyTo(exth, offset);
            offset += rec.Length;
        }

        const int mobiHeaderLen = 232;
        int fullNameOffset = 16 + mobiHeaderLen + exth.Length;
        byte[] rec0 = new byte[fullNameOffset + titleBytes.Length + 2];

        // PalmDOC header
        BinaryPrimitives.WriteUInt16BigEndian(rec0.AsSpan(0, 2), 1); // no compression
        BinaryPrimitives.WriteUInt32BigEndian(rec0.AsSpan(4, 4), (uint)textBytes.Length);
        BinaryPrimitives.WriteUInt16BigEndian(rec0.AsSpan(8, 2), 1); // 1 text record
        BinaryPrimitives.WriteUInt16BigEndian(rec0.AsSpan(10, 2), 4096);

        // MOBI header
        Encoding.ASCII.GetBytes("MOBI").CopyTo(rec0, 16);
        BinaryPrimitives.WriteUInt32BigEndian(rec0.AsSpan(16 + 4, 4), mobiHeaderLen);
        BinaryPrimitives.WriteUInt32BigEndian(rec0.AsSpan(16 + 8, 4), 2); // book
        BinaryPrimitives.WriteUInt32BigEndian(rec0.AsSpan(16 + 12, 4), 65001); // UTF-8
        BinaryPrimitives.WriteUInt32BigEndian(rec0.AsSpan(16 + 20, 4), 6); // version 6
        BinaryPrimitives.WriteUInt32BigEndian(rec0.AsSpan(16 + 68, 4), (uint)fullNameOffset);
        BinaryPrimitives.WriteUInt32BigEndian(rec0.AsSpan(16 + 72, 4), (uint)titleBytes.Length);
        BinaryPrimitives.WriteUInt32BigEndian(rec0.AsSpan(16 + 76, 4), 0x042A); // vi-VN
        BinaryPrimitives.WriteUInt32BigEndian(rec0.AsSpan(16 + 88, 4), 6); // min version
        BinaryPrimitives.WriteUInt32BigEndian(rec0.AsSpan(16 + 92, 4), 2); // firstImageIndex -> record 2
        BinaryPrimitives.WriteUInt32BigEndian(rec0.AsSpan(16 + 112, 4), 0x40); // EXTH present
        foreach (int idxOffset in new[] { 80, 84, 96, 100, 104, 108 })
            BinaryPrimitives.WriteUInt32BigEndian(rec0.AsSpan(16 + idxOffset, 4), uint.MaxValue);

        exth.CopyTo(rec0, 16 + mobiHeaderLen);
        titleBytes.CopyTo(rec0, fullNameOffset);

        const ushort numRecs = 3;
        int headerSize = 78 + (numRecs * 8) + 2;
        byte[] pdb = new byte[headerSize + rec0.Length + textBytes.Length + SamplePngCover.Length];
        Encoding.ASCII.GetBytes("TestBook").CopyTo(pdb, 0);
        Encoding.ASCII.GetBytes("BOOK").CopyTo(pdb, 60);
        Encoding.ASCII.GetBytes("MOBI").CopyTo(pdb, 64);
        BinaryPrimitives.WriteUInt16BigEndian(pdb.AsSpan(76, 2), numRecs);
        BinaryPrimitives.WriteUInt32BigEndian(pdb.AsSpan(78, 4), (uint)headerSize);
        BinaryPrimitives.WriteUInt32BigEndian(pdb.AsSpan(86, 4), (uint)(headerSize + rec0.Length));
        BinaryPrimitives.WriteUInt32BigEndian(pdb.AsSpan(94, 4), (uint)(headerSize + rec0.Length + textBytes.Length));
        rec0.CopyTo(pdb, headerSize);
        textBytes.CopyTo(pdb, headerSize + rec0.Length);
        SamplePngCover.CopyTo(pdb, headerSize + rec0.Length + textBytes.Length);
        return pdb;
    }

    private static void WriteZipEntry(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}
