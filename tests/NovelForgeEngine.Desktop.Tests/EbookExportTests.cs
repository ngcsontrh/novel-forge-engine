using System.IO.Compression;
using System.Text;
using NovelForgeEngine.Desktop.Services.Export;
using NovelForgeEngine.Desktop.Services.Import;
using SkiaSharp;

namespace NovelForgeEngine.Desktop.Tests;

public sealed class EbookExportTests : IDisposable
{
    private readonly string _tempDir;

    public EbookExportTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"novelforge-export-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public async Task BuildEpubPartsAsync_SingleFile_ProducesValidEpub3AndRoundTripsWithImporter()
    {
        var ct = TestContext.Current.CancellationToken;
        byte[] coverBytes = CreateSampleImageBytes(1200, 1800, SKEncodedImageFormat.Png, 100);
        var metadata = new ExportBookMetadata(
            Title: "Đấu Phá: <Thương Khung> & \"Thần\"",
            Author: "Thiên Tằm Thổ Đậu",
            Tags: "Huyền huyễn, Tiên hiệp, ",
            Description: "Mô tả ngắn & đặc sắc.",
            SourceUrl: "source_book.epub",
            CoverBytes: coverBytes);

        var chapters = new[]
        {
            new ExportChapter("Nội dung", "Chương 1: Khởi đầu", "Đoạn một.\nDòng phụ.\n\nĐoạn hai & <Hệ thống>."),
            new ExportChapter("Nội dung", "Chương 2: Tiếp theo", "Nội dung chương hai."),
        };

        var service = new EbookExportService();
        var options = new EpubExportOptions(
            Language: "vi",
            IncludeCover: true,
            CompressCover: true,
            CoverMaxWidth: 600,
            CoverQuality: 70,
            CompressionLevel: 9,
            SplitMode: EpubSplitMode.None);

        var parts = await service.BuildEpubPartsAsync(metadata, chapters, options, cancellationToken: ct);

        Assert.Single(parts);
        var part = parts[0];
        Assert.Equal("Đấu Phá Thương Khung & Thần.epub", part.Filename);
        Assert.Equal(1, part.PartNumber);
        Assert.Equal(1, part.TotalParts);
        Assert.Equal(2, part.ChapterCount);

        using (var ms = new MemoryStream(part.Data))
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Read))
        {
            Assert.NotEmpty(zip.Entries);
            Assert.Equal("mimetype", zip.Entries[0].FullName);
            Assert.Equal(zip.Entries[0].Length, zip.Entries[0].CompressedLength);
            Assert.Equal("application/epub+zip", ReadEntryText(zip.Entries[0]));

            var opf = ReadEntryText(zip.GetEntry("OEBPS/content.opf")!);
            Assert.Contains("version=\"3.0\"", opf, StringComparison.Ordinal);
            Assert.Contains($"<dc:identifier id=\"book-id\">{EpubDocumentGenerator.BuildIdentifier(metadata)}</dc:identifier>", opf, StringComparison.Ordinal);
            Assert.Contains("<dc:subject>Huyền huyễn</dc:subject>", opf, StringComparison.Ordinal);
            Assert.Contains("<dc:subject>Tiên hiệp</dc:subject>", opf, StringComparison.Ordinal);
            Assert.Contains("<dc:source>source_book.epub</dc:source>", opf, StringComparison.Ordinal);
            Assert.Contains("<meta name=\"cover\" content=\"cover-image\"/>", opf, StringComparison.Ordinal);
            Assert.Contains("href=\"cover.jpg\" media-type=\"image/jpeg\" properties=\"cover-image\"", opf, StringComparison.Ordinal);

            var nav = ReadEntryText(zip.GetEntry("OEBPS/nav.xhtml")!);
            Assert.Contains("epub:type=\"toc\"", nav, StringComparison.Ordinal);
            Assert.Contains("<h1>Mục lục</h1>", nav, StringComparison.Ordinal);
            Assert.DoesNotContain("<span>", nav, StringComparison.Ordinal);

            var ch1 = ReadEntryText(zip.GetEntry("OEBPS/chapter-0001.xhtml")!);
            Assert.DoesNotContain("<style", ch1, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("<p>Đoạn một.<br/>Dòng phụ.</p>", ch1, StringComparison.Ordinal);
            Assert.Contains("<p>Đoạn hai &amp; &lt;Hệ thống&gt;.</p>", ch1, StringComparison.Ordinal);
        }

        string epubPath = Path.Combine(_tempDir, part.Filename);
        await File.WriteAllBytesAsync(epubPath, part.Data, ct);

        var imported = await new EpubEbookImporter().ImportAsync(epubPath, ct);
        Assert.Equal(metadata.Title, imported.Title);
        Assert.Equal(metadata.Author, imported.Author);
        Assert.Equal("vi", imported.Language);
        Assert.Equal("Huyền huyễn, Tiên hiệp", imported.Tags);
        Assert.NotNull(imported.CoverBytes);
        var allImportedChapters = imported.Volumes.SelectMany(v => v.Chapters).ToList();
        Assert.Equal(2, allImportedChapters.Count);
        Assert.Equal("Chương 1: Khởi đầu", allImportedChapters[0].Title);
        Assert.Contains("Đoạn một.", allImportedChapters[0].Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BuildEpubPartsAsync_SplitByChaptersAndByParts_ProducesExpectedPartsAndFilenames()
    {
        var ct = TestContext.Current.CancellationToken;
        var metadata = new ExportBookMetadata("Truyện Dài", string.Empty, string.Empty, string.Empty, string.Empty, null);
        var chapters = Enumerable.Range(1, 5)
            .Select(i => new ExportChapter("Quyển 1", $"Chương {i}", $"Nội dung {i}."))
            .ToList();

        var service = new EbookExportService();

        var byChapters = await service.BuildEpubPartsAsync(
            metadata,
            chapters,
            new EpubExportOptions(SplitMode: EpubSplitMode.Chapters, ChaptersPerPart: 2, IncludeCover: false),
            cancellationToken: ct);

        Assert.Equal(3, byChapters.Count);
        Assert.Equal(["Truyện Dài - 01.epub", "Truyện Dài - 02.epub", "Truyện Dài - 03.epub"], byChapters.Select(p => p.Filename));
        Assert.Equal([2, 2, 1], byChapters.Select(p => p.ChapterCount));

        using (var ms = new MemoryStream(byChapters[0].Data))
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Read))
        {
            string opf = ReadEntryText(zip.GetEntry("OEBPS/content.opf")!);
            Assert.Contains("<dc:title>Truyện Dài (Phần 01/03)</dc:title>", opf, StringComparison.Ordinal);
            Assert.Contains("<dc:creator>Không rõ</dc:creator>", opf, StringComparison.Ordinal);
        }

        var byParts = await service.BuildEpubPartsAsync(
            metadata,
            chapters,
            new EpubExportOptions(SplitMode: EpubSplitMode.Parts, PartCount: 2, IncludeCover: false),
            cancellationToken: ct);

        Assert.Equal(2, byParts.Count);
        Assert.Equal(["Truyện Dài - 01.epub", "Truyện Dài - 02.epub"], byParts.Select(p => p.Filename));
        Assert.Equal([3, 2], byParts.Select(p => p.ChapterCount));

        Assert.Equal("01", EpubChapterSplitter.FormatPartNumber(1, 9));
        Assert.Equal("001", EpubChapterSplitter.FormatPartNumber(1, 100));
    }

    [Fact]
    public async Task BuildEpubPartsAsync_MultiVolume_GeneratesNestedNavToc()
    {
        var ct = TestContext.Current.CancellationToken;
        var metadata = new ExportBookMetadata("Đa Quyển", "Tác giả", string.Empty, string.Empty, string.Empty, null);
        var chapters = new[]
        {
            new ExportChapter("Quyển 1: Mở đầu", "Chương 1", "Nội dung 1"),
            new ExportChapter("Quyển 1: Mở đầu", "Chương 2", "Nội dung 2"),
            new ExportChapter("Quyển 2: Cao trào", "Chương 3", "Nội dung 3"),
        };

        var parts = await new EbookExportService().BuildEpubPartsAsync(
            metadata,
            chapters,
            new EpubExportOptions(IncludeCover: false, Language: "en"),
            cancellationToken: ct);

        Assert.Single(parts);
        using var ms = new MemoryStream(parts[0].Data);
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        string nav = ReadEntryText(zip.GetEntry("OEBPS/nav.xhtml")!);

        Assert.Contains("<h1>Table of Contents</h1>", nav, StringComparison.Ordinal);
        Assert.Contains("<li><span>Quyển 1: Mở đầu</span><ol>", nav, StringComparison.Ordinal);
        Assert.Contains("<li><span>Quyển 2: Cao trào</span><ol>", nav, StringComparison.Ordinal);
        Assert.Contains("<a href=\"chapter-0003.xhtml\">Chương 3</a>", nav, StringComparison.Ordinal);
    }

    [Fact]
    public void EpubCoverProcessor_FitCoverDimensionsAndCompressJpeg_WorksCorrectly()
    {
        Assert.Equal((600, 900), EpubCoverProcessor.FitCoverDimensions(1200, 1800, 600));
        Assert.Equal((400, 600), EpubCoverProcessor.FitCoverDimensions(400, 600, 600));
        Assert.Equal((480, 960), EpubCoverProcessor.FitCoverDimensions(1000, 2000, 600));
        Assert.Equal((0, 0), EpubCoverProcessor.FitCoverDimensions(0, 100, 600));

        byte[] largePng = CreateSampleImageBytes(1200, 1800, SKEncodedImageFormat.Png, 100);
        var compressed = EpubCoverProcessor.PrepareCover(largePng, new EpubExportOptions(CoverMaxWidth: 600, CoverQuality: 70));

        Assert.NotNull(compressed);
        Assert.Equal("image/jpeg", compressed.MediaType);
        Assert.Equal("jpg", compressed.Extension);
        using (var decoded = SKBitmap.Decode(compressed.Data))
        {
            Assert.NotNull(decoded);
            Assert.Equal(600, decoded.Width);
            Assert.Equal(900, decoded.Height);
        }

        byte[] smallJpeg = CreateSampleImageBytes(200, 300, SKEncodedImageFormat.Jpeg, 50);
        var preserved = EpubCoverProcessor.PrepareCover(smallJpeg, new EpubExportOptions(CoverMaxWidth: 600, CoverQuality: 95));
        Assert.NotNull(preserved);
        Assert.Equal(smallJpeg.Length, preserved.Data.Length);

        var rawUncompressed = EpubCoverProcessor.PrepareCover(largePng, new EpubExportOptions(CompressCover: false));
        Assert.NotNull(rawUncompressed);
        Assert.Equal("image/png", rawUncompressed.MediaType);
        Assert.Equal("png", rawUncompressed.Extension);
        Assert.Equal(largePng.Length, rawUncompressed.Data.Length);

        Assert.Null(EpubCoverProcessor.PrepareCover(largePng, new EpubExportOptions(IncludeCover: false)));
    }

    [Fact]
    public async Task BuildTextArchiveAsync_CreatesNumberedUtf8TxtEntries()
    {
        var ct = TestContext.Current.CancellationToken;
        var chapters = new[]
        {
            new ExportChapter("Quyển 1", "Chương 1: A/B?*", "Dòng 1   \r\n\r\n\r\n\r\nDòng 2\rDòng 3"),
            new ExportChapter("Quyển 1", "   ", "Chỉ một dòng."),
        };

        byte[] zipBytes = await new EbookExportService().BuildTextArchiveAsync(chapters, compressionLevel: 9, ct);
        Assert.NotEmpty(zipBytes);

        using var ms = new MemoryStream(zipBytes);
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        Assert.Equal(2, zip.Entries.Count);
        Assert.Equal("0001 - Chương 1 AB.txt", zip.Entries[0].FullName);
        Assert.Equal("0002.txt", zip.Entries[1].FullName);

        byte[] rawFirst = ReadEntryBytes(zip.Entries[0]);
        Assert.False(rawFirst.Length >= 3 && rawFirst[0] == 0xEF && rawFirst[1] == 0xBB && rawFirst[2] == 0xBF);
        string textFirst = Encoding.UTF8.GetString(rawFirst);
        Assert.Equal("Dòng 1\n\nDòng 2\nDòng 3", textFirst);

        Assert.Equal("Chỉ một dòng.", ReadEntryText(zip.Entries[1]));
        Assert.Equal("book.zip", EpubFilenameHelper.SafeZipFilename(" /:*? "));
        Assert.Equal("source_book.zip", EpubFilenameHelper.SafeZipFilename(" /:*? ", fallback: "source_book"));
    }

    [Fact]
    public void EpubCoverProcessor_CropToKindleAspectRatio_CropsWideAndTallAndSkipsAlreadyFitted()
    {
        byte[] widePng = CreateSampleImageBytes(1000, 1000, SKEncodedImageFormat.Png, 100);
        var croppedWide = EpubCoverProcessor.CropToKindleAspectRatio(widePng);
        Assert.NotNull(croppedWide);
        Assert.True(croppedWide.WasModified);
        Assert.Equal(625, croppedWide.Width);
        Assert.Equal(1000, croppedWide.Height);
        using (var decoded = SKBitmap.Decode(croppedWide.Data))
        {
            Assert.NotNull(decoded);
            Assert.Equal(625, decoded.Width);
            Assert.Equal(1000, decoded.Height);
        }

        byte[] tallPng = CreateSampleImageBytes(500, 1200, SKEncodedImageFormat.Png, 100);
        var croppedTall = EpubCoverProcessor.CropToKindleAspectRatio(tallPng);
        Assert.NotNull(croppedTall);
        Assert.True(croppedTall.WasModified);
        Assert.Equal(500, croppedTall.Width);
        Assert.Equal(800, croppedTall.Height);
        using (var decoded = SKBitmap.Decode(croppedTall.Data))
        {
            Assert.NotNull(decoded);
            Assert.Equal(500, decoded.Width);
            Assert.Equal(800, decoded.Height);
        }

        byte[] kindleJpeg = CreateSampleImageBytes(600, 960, SKEncodedImageFormat.Jpeg, 90);
        var unchanged = EpubCoverProcessor.CropToKindleAspectRatio(kindleJpeg);
        Assert.NotNull(unchanged);
        Assert.False(unchanged.WasModified);
        Assert.Equal(600, unchanged.Width);
        Assert.Equal(960, unchanged.Height);
        Assert.Same(kindleJpeg, unchanged.Data);

        Assert.Null(EpubCoverProcessor.CropToKindleAspectRatio(null));
        Assert.Null(EpubCoverProcessor.CropToKindleAspectRatio([]));
    }

    private static byte[] CreateSampleImageBytes(int width, int height, SKEncodedImageFormat format, int quality)
    {
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var surface = SKSurface.Create(info);
        surface.Canvas.Clear(new SKColor(40, 90, 160));
        using var paint = new SKPaint { Color = new SKColor(230, 180, 60) };
        surface.Canvas.DrawRect(width * 0.2f, height * 0.2f, width * 0.6f, height * 0.6f, paint);
        using var image = surface.Snapshot();
        using var data = image.Encode(format, quality);
        return data.ToArray();
    }

    private static byte[] ReadEntryBytes(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    private static string ReadEntryText(ZipArchiveEntry entry) =>
        Encoding.UTF8.GetString(ReadEntryBytes(entry));
}
