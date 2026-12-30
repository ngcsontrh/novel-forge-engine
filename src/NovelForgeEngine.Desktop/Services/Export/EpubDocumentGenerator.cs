using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace NovelForgeEngine.Desktop.Services.Export;

/// <summary>
/// Generates pure EPUB 3 XML/XHTML documents without embedded CSS,
/// ported from <c>novel-forge</c>'s <c>documents.ts</c> and <c>model.ts</c>.
/// </summary>
internal static partial class EpubDocumentGenerator
{
    /// <summary>
    /// Standard EPUB <c>META-INF/container.xml</c> pointing at <c>OEBPS/content.opf</c>.
    /// </summary>
    public const string ContainerDocument =
        "<?xml version=\"1.0\"?>"
        + "<container version=\"1.0\" xmlns=\"urn:oasis:names:tc:opendocument:xmlns:container\">"
        + "<rootfiles><rootfile full-path=\"OEBPS/content.opf\" media-type=\"application/oebps-package+xml\"/></rootfiles>"
        + "</container>";

    /// <summary>
    /// Builds manifest chapter entries and volume groups preserving first-seen volume order.
    /// </summary>
    /// <param name="chapters">Ordered chapters to include in the EPUB part.</param>
    public static (IReadOnlyList<EpubChapterEntry> ChapterItems, IReadOnlyList<EpubVolumeEntry> Volumes) CreateBookStructure(
        IReadOnlyList<ExportChapter> chapters)
    {
        ArgumentNullException.ThrowIfNull(chapters);

        var chapterItems = new List<EpubChapterEntry>(chapters.Count);
        var volumeOrder = new List<string>();
        var volumeMap = new Dictionary<string, List<EpubChapterEntry>>(StringComparer.Ordinal);

        for (int index = 0; index < chapters.Count; index++)
        {
            var chapter = chapters[index];
            var entry = new EpubChapterEntry(
                Id: $"chapter-{index + 1}",
                File: $"chapter-{index + 1:D4}.xhtml",
                VolumeTitle: chapter.VolumeTitle,
                Title: chapter.Title,
                Content: chapter.Content);
            chapterItems.Add(entry);

            if (!volumeMap.TryGetValue(chapter.VolumeTitle, out var bucket))
            {
                bucket = [];
                volumeMap[chapter.VolumeTitle] = bucket;
                volumeOrder.Add(chapter.VolumeTitle);
            }

            bucket.Add(entry);
        }

        var volumes = new List<EpubVolumeEntry>(volumeOrder.Count);
        foreach (string title in volumeOrder)
            volumes.Add(new EpubVolumeEntry(title, volumeMap[title]));

        return (chapterItems, volumes);
    }

    /// <summary>
    /// Formats a split EPUB part title using the exact locale templates from <c>novel-forge</c>.
    /// </summary>
    /// <param name="title">Original book title.</param>
    /// <param name="partNumber">Zero-padded part label.</param>
    /// <param name="totalParts">Zero-padded total parts label.</param>
    /// <param name="language">Normalized language code (<c>vi</c>, <c>en</c>, <c>zh</c>).</param>
    public static string FormatPartTitle(string title, string partNumber, string totalParts, string language) =>
        language switch
        {
            "en" => $"{title} (Part {partNumber}/{totalParts})",
            "zh" => $"{title}（第{partNumber}/{totalParts}卷）",
            _ => $"{title} (Phần {partNumber}/{totalParts})",
        };

    /// <summary>
    /// Generates the EPUB 3 <c>OEBPS/content.opf</c> package document.
    /// </summary>
    /// <param name="metadata">Book metadata.</param>
    /// <param name="chapters">Ordered chapter entries.</param>
    /// <param name="cover">Optional cover asset.</param>
    /// <param name="language">Normalized language code (<c>vi</c>, <c>en</c>, <c>zh</c>).</param>
    public static string PackageDocument(
        ExportBookMetadata metadata,
        IReadOnlyList<EpubChapterEntry> chapters,
        CoverAsset? cover,
        string language = "vi")
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(chapters);

        string modified = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        string unknownAuthor = language switch
        {
            "en" => "Unknown",
            "zh" => "未知",
            _ => "Không rõ",
        };
        string author = string.IsNullOrWhiteSpace(metadata.Author) ? unknownAuthor : metadata.Author;

        var metaBuilder = new StringBuilder();
        metaBuilder.Append("<dc:identifier id=\"book-id\">").Append(EscapeXml(BuildIdentifier(metadata))).Append("</dc:identifier>");
        metaBuilder.Append("<dc:title>").Append(EscapeXml(metadata.Title)).Append("</dc:title>");
        metaBuilder.Append("<dc:language>").Append(language).Append("</dc:language>");
        metaBuilder.Append("<dc:creator>").Append(EscapeXml(author)).Append("</dc:creator>");

        string description = metadata.Description.Trim();
        if (description.Length > 0)
            metaBuilder.Append("<dc:description>").Append(EscapeXml(description)).Append("</dc:description>");

        if (!string.IsNullOrWhiteSpace(metadata.Tags))
        {
            foreach (string rawTag in metadata.Tags.Split(','))
            {
                string tag = rawTag.Trim();
                if (tag.Length > 0)
                    metaBuilder.Append("<dc:subject>").Append(EscapeXml(tag)).Append("</dc:subject>");
            }
        }

        string sourceUrl = metadata.SourceUrl.Trim();
        if (sourceUrl.Length > 0)
            metaBuilder.Append("<dc:source>").Append(EscapeXml(sourceUrl)).Append("</dc:source>");

        metaBuilder.Append("<meta property=\"dcterms:modified\">").Append(modified).Append("</meta>");
        if (cover is not null)
            metaBuilder.Append("<meta name=\"cover\" content=\"cover-image\"/>");

        var manifestBuilder = new StringBuilder();
        manifestBuilder.Append("<item id=\"nav\" href=\"nav.xhtml\" media-type=\"application/xhtml+xml\" properties=\"nav\"/>");
        if (cover is not null)
        {
            manifestBuilder
                .Append("<item id=\"cover-image\" href=\"cover.")
                .Append(cover.Extension)
                .Append("\" media-type=\"")
                .Append(cover.MediaType)
                .Append("\" properties=\"cover-image\"/>");
        }

        var spineBuilder = new StringBuilder();
        spineBuilder.Append("<itemref idref=\"nav\"/>");

        foreach (var chapter in chapters)
        {
            manifestBuilder
                .Append("<item id=\"")
                .Append(chapter.Id)
                .Append("\" href=\"")
                .Append(chapter.File)
                .Append("\" media-type=\"application/xhtml+xml\"/>");

            spineBuilder
                .Append("<itemref idref=\"")
                .Append(chapter.Id)
                .Append("\"/>");
        }

        return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>"
            + $"<package xmlns=\"http://www.idpf.org/2007/opf\" version=\"3.0\" unique-identifier=\"book-id\" xml:lang=\"{language}\">"
            + $"<metadata xmlns:dc=\"http://purl.org/dc/elements/1.1/\">{metaBuilder}</metadata>"
            + $"<manifest>{manifestBuilder}</manifest>"
            + $"<spine>{spineBuilder}</spine>"
            + "</package>";
    }

    /// <summary>
    /// Generates the EPUB 3 <c>OEBPS/nav.xhtml</c> navigation document.
    /// Uses a flat list for single-volume books and nested volume lists when multiple volumes exist.
    /// </summary>
    /// <param name="volumes">Grouped volumes and chapters.</param>
    /// <param name="language">Normalized language code (<c>vi</c>, <c>en</c>, <c>zh</c>).</param>
    public static string NavigationDocument(IReadOnlyList<EpubVolumeEntry> volumes, string language = "vi")
    {
        ArgumentNullException.ThrowIfNull(volumes);

        string tocTitle = language switch
        {
            "en" => "Table of Contents",
            "zh" => "目录",
            _ => "Mục lục",
        };

        var itemsBuilder = new StringBuilder();
        if (volumes.Count <= 1)
        {
            foreach (var volume in volumes)
            {
                foreach (var chapter in volume.Chapters)
                {
                    itemsBuilder
                        .Append("<li><a href=\"")
                        .Append(chapter.File)
                        .Append("\">")
                        .Append(EscapeXml(chapter.Title))
                        .Append("</a></li>");
                }
            }
        }
        else
        {
            foreach (var volume in volumes)
            {
                itemsBuilder
                    .Append("<li><span>")
                    .Append(EscapeXml(volume.Title))
                    .Append("</span><ol>");

                foreach (var chapter in volume.Chapters)
                {
                    itemsBuilder
                        .Append("<li><a href=\"")
                        .Append(chapter.File)
                        .Append("\">")
                        .Append(EscapeXml(chapter.Title))
                        .Append("</a></li>");
                }

                itemsBuilder.Append("</ol></li>");
            }
        }

        string body = $"<nav epub:type=\"toc\" xmlns:epub=\"http://www.idpf.org/2007/ops\"><h1>{EscapeXml(tocTitle)}</h1><ol>{itemsBuilder}</ol></nav>";
        return WrapXhtml(tocTitle, body, language);
    }

    /// <summary>
    /// Generates a pure XHTML chapter document with no CSS.
    /// </summary>
    /// <param name="chapter">Chapter entry.</param>
    /// <param name="language">Normalized language code (<c>vi</c>, <c>en</c>, <c>zh</c>).</param>
    public static string ChapterDocument(EpubChapterEntry chapter, string language = "vi")
    {
        ArgumentNullException.ThrowIfNull(chapter);

        string normalized = NormalizeExportText(chapter.Content);
        var bodyBuilder = new StringBuilder();
        bodyBuilder.Append("<h1>").Append(EscapeXml(chapter.Title)).Append("</h1>");

        if (normalized.Length > 0)
        {
            foreach (string paragraph in ParagraphSplitRegex().Split(normalized))
            {
                if (string.IsNullOrEmpty(paragraph))
                    continue;

                string escaped = EscapeXml(paragraph).Replace("\n", "<br/>", StringComparison.Ordinal);
                bodyBuilder.Append("<p>").Append(escaped).Append("</p>");
            }
        }

        return WrapXhtml(chapter.Title, bodyBuilder.ToString(), language);
    }

    /// <summary>
    /// Normalizes line endings and collapses excess blank lines for exported XHTML/TXT content,
    /// matching <c>novel-forge</c>'s <c>textArchive.ts</c> while preserving literal angle brackets.
    /// </summary>
    /// <param name="content">Raw chapter content.</param>
    public static string NormalizeExportText(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return string.Empty;

        string unified = content.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        unified = TrailingHorizontalWhitespaceRegex().Replace(unified, "\n");
        unified = ExcessNewlinesRegex().Replace(unified, "\n\n");
        return unified.Trim();
    }

    /// <summary>
    /// Escapes XML special characters (<c>&lt;</c>, <c>&gt;</c>, <c>&amp;</c>, <c>'</c>, <c>"</c>).
    /// </summary>
    /// <param name="value">Unescaped text.</param>
    public static string EscapeXml(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var sb = new StringBuilder(value.Length);
        foreach (char ch in value)
        {
            switch (ch)
            {
                case '<': sb.Append("&lt;"); break;
                case '>': sb.Append("&gt;"); break;
                case '&': sb.Append("&amp;"); break;
                case '\'': sb.Append("&apos;"); break;
                case '"': sb.Append("&quot;"); break;
                default: sb.Append(ch); break;
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Computes the deterministic FNV-1a 32-bit book identifier (<c>urn:hako:{hex}</c>).
    /// </summary>
    /// <param name="metadata">Book metadata.</param>
    public static string BuildIdentifier(ExportBookMetadata metadata)
    {
        string input = $"{metadata.SourceUrl}|{metadata.Title}|{metadata.Author}";
        uint hash = 2166136261u;
        foreach (char ch in input)
        {
            hash ^= ch;
            hash *= 16777619u;
        }

        return $"urn:hako:{hash.ToString("x", CultureInfo.InvariantCulture)}";
    }

    private static string WrapXhtml(string title, string body, string language) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>"
        + "<!DOCTYPE html>"
        + $"<html xmlns=\"http://www.w3.org/1999/xhtml\" lang=\"{language}\">"
        + $"<head><meta charset=\"UTF-8\"/><title>{EscapeXml(title)}</title></head>"
        + $"<body>{body}</body></html>";

    [GeneratedRegex(@"[ \t]+\n")]
    private static partial Regex TrailingHorizontalWhitespaceRegex();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex ExcessNewlinesRegex();

    [GeneratedRegex(@"\n\s*\n")]
    private static partial Regex ParagraphSplitRegex();
}
