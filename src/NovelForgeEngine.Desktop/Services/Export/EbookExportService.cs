using System.IO.Compression;
using System.Text;

namespace NovelForgeEngine.Desktop.Services.Export;

/// <summary>
/// Default implementation of <see cref="IEbookExportService"/>, ported 1-to-1 from <c>novel-forge</c>.
/// </summary>
internal sealed class EbookExportService : IEbookExportService
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <inheritdoc />
    public Task<IReadOnlyList<BuiltEpubPart>> BuildEpubPartsAsync(
        ExportBookMetadata metadata,
        IReadOnlyList<ExportChapter> chapters,
        EpubExportOptions? options = null,
        IProgress<(int PartNumber, int TotalParts)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(chapters);

        return Task.Run<IReadOnlyList<BuiltEpubPart>>(
            () => BuildEpubPartsCore(metadata, chapters, options, progress, cancellationToken),
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<byte[]> BuildTextArchiveAsync(
        IReadOnlyList<ExportChapter> chapters,
        int compressionLevel = 9,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chapters);

        return Task.Run(
            () => BuildTextArchiveCore(chapters, compressionLevel, cancellationToken),
            cancellationToken);
    }

    private static List<BuiltEpubPart> BuildEpubPartsCore(
        ExportBookMetadata metadata,
        IReadOnlyList<ExportChapter> chapters,
        EpubExportOptions? rawOptions,
        IProgress<(int PartNumber, int TotalParts)>? progress,
        CancellationToken cancellationToken)
    {
        var config = (rawOptions ?? new EpubExportOptions()).Normalize();
        var parts = EpubChapterSplitter.SplitChaptersIntoParts(chapters, config);
        if (parts.Count == 0)
            return [];

        var cover = EpubCoverProcessor.PrepareCover(metadata.CoverBytes, config);
        int totalParts = parts.Count;
        string totalLabel = EpubChapterSplitter.FormatPartNumber(totalParts, totalParts);
        var built = new List<BuiltEpubPart>(totalParts);

        for (int index = 0; index < totalParts; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int partNumber = index + 1;
            var partChapters = parts[index];
            progress?.Report((partNumber, totalParts));

            var partMetadata = totalParts > 1
                ? metadata with
                {
                    Title = EpubDocumentGenerator.FormatPartTitle(
                        metadata.Title,
                        EpubChapterSplitter.FormatPartNumber(partNumber, totalParts),
                        totalLabel,
                        config.Language),
                }
                : metadata;

            string? sourceFallback = string.IsNullOrWhiteSpace(metadata.SourceUrl)
                ? null
                : Path.GetFileNameWithoutExtension(metadata.SourceUrl);
            byte[] data = BuildSingleEpub(partMetadata, partChapters, config, cover, cancellationToken);
            string filename = totalParts > 1
                ? EpubFilenameHelper.SafePartFilename(metadata.Title, partNumber, totalParts, sourceFallback)
                : EpubFilenameHelper.SafeEpubFilename(metadata.Title, sourceFallback);

            built.Add(new BuiltEpubPart(data, filename, partNumber, totalParts, partChapters.Count));
        }

        return built;
    }

    private static byte[] BuildSingleEpub(
        ExportBookMetadata metadata,
        IReadOnlyList<ExportChapter> chapters,
        EpubExportOptions config,
        CoverAsset? cover,
        CancellationToken cancellationToken)
    {
        var (chapterItems, volumes) = EpubDocumentGenerator.CreateBookStructure(chapters);
        var entryCompression = MapCompressionLevel(config.CompressionLevel);

        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            // EPUB specification requires "mimetype" as the first uncompressed entry.
            WriteTextEntry(archive, "mimetype", "application/epub+zip", CompressionLevel.NoCompression);
            WriteTextEntry(archive, "META-INF/container.xml", EpubDocumentGenerator.ContainerDocument, entryCompression);
            WriteTextEntry(
                archive,
                "OEBPS/content.opf",
                EpubDocumentGenerator.PackageDocument(metadata, chapterItems, cover, config.Language),
                entryCompression);
            WriteTextEntry(
                archive,
                "OEBPS/nav.xhtml",
                EpubDocumentGenerator.NavigationDocument(volumes, config.Language),
                entryCompression);

            if (cover is not null)
            {
                var coverCompression = string.Equals(cover.MediaType, "image/jpeg", StringComparison.OrdinalIgnoreCase)
                    ? CompressionLevel.NoCompression
                    : entryCompression;
                WriteBinaryEntry(archive, $"OEBPS/cover.{cover.Extension}", cover.Data, coverCompression);
            }

            foreach (var chapter in chapterItems)
            {
                cancellationToken.ThrowIfCancellationRequested();
                WriteTextEntry(
                    archive,
                    $"OEBPS/{chapter.File}",
                    EpubDocumentGenerator.ChapterDocument(chapter, config.Language),
                    entryCompression);
            }
        }

        return memoryStream.ToArray();
    }

    private static byte[] BuildTextArchiveCore(
        IReadOnlyList<ExportChapter> chapters,
        int compressionLevel,
        CancellationToken cancellationToken)
    {
        var entryCompression = MapCompressionLevel(Math.Clamp(compressionLevel, 1, 9));

        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            for (int index = 0; index < chapters.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var chapter = chapters[index];
                string content = EpubDocumentGenerator.NormalizeExportText(chapter.Content);
                string entryName = EpubFilenameHelper.TextChapterFilename(index, chapter.Title);
                WriteTextEntry(archive, entryName, content, entryCompression);
            }
        }

        return memoryStream.ToArray();
    }

    private static void WriteTextEntry(ZipArchive archive, string entryName, string content, CompressionLevel level)
    {
        var entry = archive.CreateEntry(entryName, level);
        using var stream = entry.Open();
        byte[] bytes = Utf8NoBom.GetBytes(content);
        stream.Write(bytes);
    }

    private static void WriteBinaryEntry(ZipArchive archive, string entryName, byte[] data, CompressionLevel level)
    {
        var entry = archive.CreateEntry(entryName, level);
        using var stream = entry.Open();
        stream.Write(data);
    }

    private static CompressionLevel MapCompressionLevel(int level) => level switch
    {
        <= 3 => CompressionLevel.Fastest,
        >= 8 => CompressionLevel.SmallestSize,
        _ => CompressionLevel.Optimal,
    };
}
