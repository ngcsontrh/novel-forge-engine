using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace NovelForgeEngine.Desktop.Services.Import;

/// <summary>
/// Imports EPUB 2/3 archives using <see cref="ZipArchive"/> and <see cref="XDocument"/>, extracting plain text only.
/// </summary>
internal sealed class EpubEbookImporter : IEbookFormatImporter
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly UTF8Encoding ReplacementUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

    /// <inheritdoc />
    public IReadOnlyList<string> SupportedExtensions { get; } = [".epub"];

    /// <inheritdoc />
    public Task<ImportedEbook> ImportAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        return Task.Run(() => ImportCore(filePath, cancellationToken), cancellationToken);
    }

    private static ImportedEbook ImportCore(string filePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(filePath))
            throw new EbookImportException($"Không tìm thấy tệp: {Path.GetFileName(filePath)}.");

        try
        {
            using var archive = ZipFile.OpenRead(filePath);
            var entriesByPath = BuildEntryLookup(archive);

            if (entriesByPath.TryGetValue("mimetype", out var mimetypeEntry))
            {
                string mimetype = ReadEntryText(mimetypeEntry).Trim();
                if (!string.Equals(mimetype, "application/epub+zip", StringComparison.Ordinal))
                    throw new EbookImportException("Tệp tải lên không phải EPUB hợp lệ.");
            }

            string? opfPath = ResolveOpfPath(entriesByPath);
            if (opfPath is null || !entriesByPath.TryGetValue(opfPath, out var opfEntry))
                throw new EbookImportException("Tệp EPUB thiếu tệp cấu trúc OPF.");

            var opfDoc = LoadXml(opfEntry);
            string opfDir = GetDirectoryPath(opfPath);

            string title = FirstNonEmpty(
                FindMetadataValue(opfDoc, "title"),
                ChapterTextSplitter.SanitizeTitleFromFileName(filePath));
            string author = FindMetadataValue(opfDoc, "creator") ?? string.Empty;
            string rawLanguage = FindMetadataValue(opfDoc, "language") ?? string.Empty;
            string tags = string.Join(", ", FindMetadataValues(opfDoc, "subject"));
            string description = HtmlToPlainTextConverter.Convert(FindMetadataValue(opfDoc, "description"));

            var manifest = ParseManifest(opfDoc, opfDir);
            var spineIds = ParseSpineIds(opfDoc);
            var tocTitles = ParseTocTitles(entriesByPath, manifest);
            byte[]? coverBytes = ExtractCoverBytes(entriesByPath, opfDoc, manifest);

            var chapters = new List<ImportedChapter>();
            foreach (string idRef in spineIds)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!manifest.TryGetValue(idRef, out var item))
                    continue;

                if (!IsHtmlMediaType(item.MediaType, item.Path))
                    continue;

                if (IsNavItem(item.Properties))
                    continue;

                if (!entriesByPath.TryGetValue(item.Path, out var chapterEntry))
                    continue;

                string html = ReadEntryText(chapterEntry);
                string bodyHtml = HtmlToPlainTextConverter.ExtractBody(html);
                string plain = HtmlToPlainTextConverter.Convert(bodyHtml);
                if (string.IsNullOrWhiteSpace(plain))
                    continue;

                string? tocTitle = tocTitles.GetValueOrDefault(item.Path);
                string? heading = HtmlToPlainTextConverter.ExtractFirstHeading(bodyHtml);
                string? htmlTitle = HtmlToPlainTextConverter.ExtractHtmlTitle(html);

                string chapterTitle = FirstNonEmpty(
                    tocTitle,
                    heading,
                    htmlTitle,
                    $"Chương {chapters.Count + 1}");

                string body = HtmlToPlainTextConverter.StripLeadingTitleLine(plain, chapterTitle);
                if (string.IsNullOrWhiteSpace(body) && heading is not null)
                    body = HtmlToPlainTextConverter.StripLeadingTitleLine(plain, heading);
                if (string.IsNullOrWhiteSpace(body))
                    body = plain;

                chapters.Add(new ImportedChapter(chapterTitle, body));
            }

            if (chapters.Count == 0)
                throw new EbookImportException("Tệp EPUB không chứa chương văn bản nào.");

            IReadOnlyList<ImportedVolume> volumes;
            if (chapters.Count == 1)
            {
                var split = ChapterTextSplitter.Split(chapters[0].Content, chapters[0].Title);
                volumes = split.Count > 0
                    ? split
                    : [new ImportedVolume(ChapterTextSplitter.DefaultVolumeName, chapters)];
            }
            else
            {
                volumes = [new ImportedVolume(ChapterTextSplitter.DefaultVolumeName, chapters)];
            }

            string sampleText = volumes[0].Chapters.Count > 0 ? volumes[0].Chapters[0].Content : string.Empty;
            string language = ChapterTextSplitter.NormalizeLanguage(rawLanguage, sampleText);

            return new ImportedEbook(
                Title: title,
                Author: author,
                Language: language,
                Tags: tags,
                Description: description,
                SourceFileName: Path.GetFileName(filePath),
                Volumes: volumes,
                CoverBytes: coverBytes);
        }
        catch (Exception ex) when (ex is InvalidDataException or XmlException)
        {
            throw new EbookImportException($"Tệp EPUB không hợp lệ hoặc bị hỏng: {ex.Message}", ex);
        }
    }

    private static Dictionary<string, ZipArchiveEntry> BuildEntryLookup(ZipArchive archive)
    {
        var map = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
        {
            string normalized = NormalizeArchivePath(entry.FullName);
            if (normalized.Length > 0 && !normalized.EndsWith('/'))
                map[normalized] = entry;
        }

        return map;
    }

    private static string? ResolveOpfPath(Dictionary<string, ZipArchiveEntry> entries)
    {
        if (entries.TryGetValue("META-INF/container.xml", out var containerEntry))
        {
            var containerDoc = LoadXml(containerEntry);
            string? fullPath = containerDoc
                .Descendants()
                .FirstOrDefault(e => e.Name.LocalName.Equals("rootfile", StringComparison.OrdinalIgnoreCase))
                ?.Attribute("full-path")
                ?.Value;

            if (!string.IsNullOrWhiteSpace(fullPath))
                return NormalizeArchivePath(Uri.UnescapeDataString(fullPath));
        }

        return entries.Keys.FirstOrDefault(k => k.EndsWith(".opf", StringComparison.OrdinalIgnoreCase));
    }

    private static string? FindMetadataValue(XDocument opfDoc, string localName)
    {
        var metadata = opfDoc
            .Descendants()
            .FirstOrDefault(e => e.Name.LocalName.Equals("metadata", StringComparison.OrdinalIgnoreCase));

        if (metadata is null)
            return null;

        string? value = metadata
            .Elements()
            .FirstOrDefault(e => e.Name.LocalName.Equals(localName, StringComparison.OrdinalIgnoreCase))
            ?.Value;

        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static IEnumerable<string> FindMetadataValues(XDocument opfDoc, string localName)
    {
        var metadata = opfDoc
            .Descendants()
            .FirstOrDefault(e => e.Name.LocalName.Equals("metadata", StringComparison.OrdinalIgnoreCase));

        if (metadata is null)
            yield break;

        foreach (var el in metadata.Elements())
        {
            if (!el.Name.LocalName.Equals(localName, StringComparison.OrdinalIgnoreCase))
                continue;

            string value = el.Value.Trim();
            if (!string.IsNullOrWhiteSpace(value))
                yield return value;
        }
    }

    private static Dictionary<string, ManifestItem> ParseManifest(XDocument opfDoc, string opfDir)
    {
        var manifest = new Dictionary<string, ManifestItem>(StringComparer.Ordinal);
        var manifestEl = opfDoc
            .Descendants()
            .FirstOrDefault(e => e.Name.LocalName.Equals("manifest", StringComparison.OrdinalIgnoreCase));

        if (manifestEl is null)
            return manifest;

        foreach (var el in manifestEl.Elements())
        {
            if (!el.Name.LocalName.Equals("item", StringComparison.OrdinalIgnoreCase))
                continue;

            string? id = el.Attribute("id")?.Value;
            string? href = el.Attribute("href")?.Value;
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(href))
                continue;

            string resolved = ResolveRelativePath(opfDir, href);
            string mediaType = el.Attribute("media-type")?.Value ?? string.Empty;
            string properties = el.Attribute("properties")?.Value ?? string.Empty;
            manifest[id] = new ManifestItem(resolved, mediaType, properties);
        }

        return manifest;
    }

    private static List<string> ParseSpineIds(XDocument opfDoc)
    {
        var spineIds = new List<string>();
        var spineEl = opfDoc
            .Descendants()
            .FirstOrDefault(e => e.Name.LocalName.Equals("spine", StringComparison.OrdinalIgnoreCase));

        if (spineEl is null)
            return spineIds;

        foreach (var el in spineEl.Elements())
        {
            if (!el.Name.LocalName.Equals("itemref", StringComparison.OrdinalIgnoreCase))
                continue;

            string? idRef = el.Attribute("idref")?.Value;
            if (!string.IsNullOrWhiteSpace(idRef))
                spineIds.Add(idRef);
        }

        return spineIds;
    }

    private static Dictionary<string, string> ParseTocTitles(
        Dictionary<string, ZipArchiveEntry> entries,
        Dictionary<string, ManifestItem> manifest)
    {
        var titles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var navItem = manifest.Values.FirstOrDefault(m => IsNavItem(m.Properties));
        if (navItem is not null && entries.TryGetValue(navItem.Path, out var navEntry))
        {
            TryParseEpub3Nav(navEntry, GetDirectoryPath(navItem.Path), titles);
        }

        if (titles.Count == 0)
        {
            var ncxItem = manifest.Values.FirstOrDefault(m =>
                m.MediaType.Equals("application/x-dtbncx+xml", StringComparison.OrdinalIgnoreCase)
                || m.Path.EndsWith(".ncx", StringComparison.OrdinalIgnoreCase));

            if (ncxItem is not null && entries.TryGetValue(ncxItem.Path, out var ncxEntry))
                TryParseNcx(ncxEntry, GetDirectoryPath(ncxItem.Path), titles);
        }

        return titles;
    }

    private static void TryParseEpub3Nav(
        ZipArchiveEntry navEntry,
        string navDir,
        Dictionary<string, string> titles)
    {
        try
        {
            var doc = LoadXml(navEntry);
            foreach (var link in doc.Descendants().Where(e => e.Name.LocalName.Equals("a", StringComparison.OrdinalIgnoreCase)))
            {
                string? href = link.Attribute("href")?.Value;
                string label = HtmlToPlainTextConverter.NormalizePlainText(link.Value).Replace('\n', ' ').Trim();
                if (string.IsNullOrWhiteSpace(href) || string.IsNullOrWhiteSpace(label))
                    continue;

                string pathOnly = StripFragment(href);
                if (pathOnly.Length == 0)
                    continue;

                string resolved = ResolveRelativePath(navDir, pathOnly);
                titles.TryAdd(resolved, label);
            }
        }
        catch (XmlException)
        {
            // Ignore malformed nav markup and fall back to chapter headings.
        }
    }

    private static void TryParseNcx(
        ZipArchiveEntry ncxEntry,
        string ncxDir,
        Dictionary<string, string> titles)
    {
        try
        {
            var doc = LoadXml(ncxEntry);
            foreach (var navPoint in doc.Descendants().Where(e => e.Name.LocalName.Equals("navPoint", StringComparison.OrdinalIgnoreCase)))
            {
                string? label = navPoint
                    .Elements()
                    .FirstOrDefault(e => e.Name.LocalName.Equals("navLabel", StringComparison.OrdinalIgnoreCase))
                    ?.Elements()
                    .FirstOrDefault(e => e.Name.LocalName.Equals("text", StringComparison.OrdinalIgnoreCase))
                    ?.Value;

                string? src = navPoint
                    .Elements()
                    .FirstOrDefault(e => e.Name.LocalName.Equals("content", StringComparison.OrdinalIgnoreCase))
                    ?.Attribute("src")
                    ?.Value;

                if (string.IsNullOrWhiteSpace(label) || string.IsNullOrWhiteSpace(src))
                    continue;

                string pathOnly = StripFragment(src);
                if (pathOnly.Length == 0)
                    continue;

                string resolved = ResolveRelativePath(ncxDir, pathOnly);
                titles.TryAdd(resolved, label.Trim());
            }
        }
        catch (XmlException)
        {
            // Ignore malformed NCX markup and fall back to chapter headings.
        }
    }

    private static bool IsHtmlMediaType(string mediaType, string path)
    {
        if (mediaType.Equals("application/xhtml+xml", StringComparison.OrdinalIgnoreCase)
            || mediaType.Equals("text/html", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return path.EndsWith(".xhtml", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".htm", StringComparison.OrdinalIgnoreCase);
    }

    private static byte[]? ExtractCoverBytes(
        Dictionary<string, ZipArchiveEntry> entries,
        XDocument opfDoc,
        Dictionary<string, ManifestItem> manifest)
    {
        string? legacyCoverId = opfDoc
            .Descendants()
            .Where(e => e.Name.LocalName.Equals("meta", StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault(e => string.Equals(e.Attribute("name")?.Value, "cover", StringComparison.OrdinalIgnoreCase))
            ?.Attribute("content")
            ?.Value;

        ManifestItem? coverItem = manifest.Values.FirstOrDefault(item =>
            HasProperty(item.Properties, "cover-image")
            || (!string.IsNullOrWhiteSpace(legacyCoverId)
                && manifest.TryGetValue(legacyCoverId, out var legacy)
                && ReferenceEquals(item, legacy)));

        if (coverItem is null
            || !coverItem.MediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
            || !entries.TryGetValue(coverItem.Path, out var entry))
        {
            return null;
        }

        using var stream = entry.Open();
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        byte[] bytes = ms.ToArray();
        return bytes.Length > 0 ? bytes : null;
    }

    private static bool HasProperty(string properties, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(properties))
            return false;

        foreach (string token in properties.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Equals(propertyName, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static bool IsNavItem(string properties) => HasProperty(properties, "nav");

    private static XDocument LoadXml(ZipArchiveEntry entry)
    {
        string text = ReadEntryText(entry);
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
        };
        using var stringReader = new StringReader(text);
        using var xmlReader = XmlReader.Create(stringReader, settings);
        return XDocument.Load(xmlReader);
    }

    private static string ReadEntryText(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        byte[] bytes = ms.ToArray();
        ReadOnlySpan<byte> span = bytes;
        if (span.Length >= 3 && span[0] == 0xEF && span[1] == 0xBB && span[2] == 0xBF)
            span = span[3..];

        try
        {
            return StrictUtf8.GetString(span);
        }
        catch (DecoderFallbackException)
        {
            return ReplacementUtf8.GetString(span);
        }
    }

    private static string NormalizeArchivePath(string path)
    {
        string normalized = path.Replace('\\', '/').Trim();
        while (normalized.StartsWith("./", StringComparison.Ordinal))
            normalized = normalized[2..];

        return normalized.TrimStart('/');
    }

    private static string GetDirectoryPath(string normalizedPath)
    {
        int idx = normalizedPath.LastIndexOf('/');
        return idx >= 0 ? normalizedPath[..idx] : string.Empty;
    }

    private static string ResolveRelativePath(string baseDir, string href)
    {
        string decoded = Uri.UnescapeDataString(StripFragment(href)).Replace('\\', '/');
        if (decoded.StartsWith('/'))
            return NormalizeSegments(decoded);

        string combined = string.IsNullOrEmpty(baseDir) ? decoded : $"{baseDir}/{decoded}";
        return NormalizeSegments(combined);
    }

    private static string NormalizeSegments(string path)
    {
        var stack = new List<string>();
        foreach (string part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == ".")
                continue;
            if (part == "..")
            {
                if (stack.Count > 0)
                    stack.RemoveAt(stack.Count - 1);
                continue;
            }

            stack.Add(part);
        }

        return string.Join('/', stack);
    }

    private static string StripFragment(string href)
    {
        int hashIdx = href.IndexOf('#', StringComparison.Ordinal);
        string noHash = hashIdx >= 0 ? href[..hashIdx] : href;
        int queryIdx = noHash.IndexOf('?', StringComparison.Ordinal);
        return queryIdx >= 0 ? noHash[..queryIdx] : noHash;
    }

    private static string FirstNonEmpty(params string?[] candidates)
    {
        foreach (string? value in candidates)
        {
            if (!string.IsNullOrWhiteSpace(value))
                return value.Trim();
        }

        return string.Empty;
    }

    private sealed record ManifestItem(string Path, string MediaType, string Properties);
}
