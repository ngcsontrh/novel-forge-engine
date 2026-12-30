using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;
using OxyMobi;

namespace NovelForgeEngine.Desktop.Services.Import;

/// <summary>
/// Imports Kindle/Mobipocket ebooks (<c>.mobi</c>, <c>.azw3</c>, <c>.azw</c>, <c>.prc</c>)
/// using <c>OxyMobi</c> and extracts plain text only.
/// </summary>
internal sealed partial class MobiEbookImporter : IEbookFormatImporter
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly UTF8Encoding ReplacementUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

    /// <inheritdoc />
    public IReadOnlyList<string> SupportedExtensions { get; } = [".mobi", ".azw3", ".azw", ".prc"];

    /// <inheritdoc />
    public Task<ImportedEbook> ImportAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        return Task.Run(() => ImportCore(filePath, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Parses decompressed MOBI/KF8 RAWML markup into plain-text volumes and chapters.
    /// </summary>
    /// <param name="rawmlHtml">Raw HTML/XHTML markup extracted from the document.</param>
    /// <param name="fallbackTitle">Fallback title used when no chapter headings exist.</param>
    /// <returns>Ordered volumes containing plain-text chapters.</returns>
    internal static IReadOnlyList<ImportedVolume> ParseRawmlHtml(string rawmlHtml, string fallbackTitle)
    {
        if (string.IsNullOrWhiteSpace(rawmlHtml))
            return [];

        string[] rawSections = PageBreakRegex().Split(rawmlHtml);
        var chapters = new List<ImportedChapter>();

        foreach (string section in rawSections)
        {
            string plain = HtmlToPlainTextConverter.Convert(section);
            if (string.IsNullOrWhiteSpace(plain))
                continue;

            string? heading = HtmlToPlainTextConverter.ExtractFirstHeading(section);
            string title = string.IsNullOrWhiteSpace(heading)
                ? $"Chương {chapters.Count + 1}"
                : heading;

            string body = HtmlToPlainTextConverter.StripLeadingTitleLine(plain, heading);
            if (string.IsNullOrWhiteSpace(body))
                body = plain;

            chapters.Add(new ImportedChapter(title, body));
        }

        if (chapters.Count == 0)
            return [];

        if (chapters.Count == 1)
        {
            var split = ChapterTextSplitter.Split(chapters[0].Content, chapters[0].Title);
            if (split.Count > 0)
                return split;
        }

        return [new ImportedVolume(ChapterTextSplitter.DefaultVolumeName, chapters)];
    }

    private static ImportedEbook ImportCore(string filePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(filePath))
            throw new EbookImportException($"Không tìm thấy tệp: {Path.GetFileName(filePath)}.");

        try
        {
            using var doc = MobiDocument.LoadFile(filePath);
            cancellationToken.ThrowIfCancellationRequested();

            if (doc.IsEncrypted)
                throw new EbookImportException("Tệp MOBI/AZW3 có bảo vệ DRM nên không thể trích xuất văn bản.");

            if (doc.IsHybrid)
            {
                try
                {
                    doc.ParseKf8();
                }
                catch (MobiException)
                {
                    // Fall back to the default parsed representation when the KF8 section is unavailable.
                }
            }

            string title = FirstNonEmpty(
                doc.Title,
                doc.GetFullName(),
                ChapterTextSplitter.SanitizeTitleFromFileName(filePath));
            string author = doc.Author?.Trim() ?? string.Empty;
            string description = HtmlToPlainTextConverter.Convert(doc.Description);

            byte[] rawmlBytes = doc.GetRawml();
            cancellationToken.ThrowIfCancellationRequested();

            string rawmlHtml = DecodeRawml(rawmlBytes);
            var volumes = ParseRawmlHtml(rawmlHtml, title);
            if (volumes.Count == 0)
                throw new EbookImportException("Tệp MOBI/AZW3 không chứa nội dung văn bản.");

            string sampleText = volumes[0].Chapters.Count > 0 ? volumes[0].Chapters[0].Content : string.Empty;
            string language = ChapterTextSplitter.NormalizeLanguage(doc.Language, sampleText);
            byte[]? coverBytes = TryExtractCoverBytes(filePath);

            return new ImportedEbook(
                Title: title,
                Author: author,
                Language: language,
                Tags: string.Empty,
                Description: description,
                SourceFileName: Path.GetFileName(filePath),
                Volumes: volumes,
                CoverBytes: coverBytes);
        }
        catch (MobiException ex)
        {
            throw new EbookImportException($"OxyMobi không thể đọc tệp MOBI/AZW3 ({ex.ErrorCode}): {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Attempts to read the embedded cover image bytes from a PalmDB/MOBI/AZW3 file.
    /// Returns <see langword="null"/> if no valid cover image is present.
    /// </summary>
    /// <param name="filePath">Path to the MOBI/AZW3/AZW/PRC file.</param>
    /// <returns>Raw image bytes, or <see langword="null"/> when unavailable.</returns>
    internal static byte[]? TryExtractCoverBytes(string filePath)
    {
        try
        {
            byte[] fileBytes = File.ReadAllBytes(filePath);
            if (fileBytes.Length < 80)
                return null;

            ushort numRecords = BinaryPrimitives.ReadUInt16BigEndian(fileBytes.AsSpan(76, 2));
            if (numRecords == 0 || fileBytes.Length < 78 + (numRecords * 8))
                return null;

            ReadOnlySpan<byte> rec0 = GetRecordSpan(fileBytes, 0, numRecords);
            if (rec0.Length < 132 || !rec0.Slice(16, 4).SequenceEqual("MOBI"u8))
                return null;

            uint mobiHeaderLen = BinaryPrimitives.ReadUInt32BigEndian(rec0.Slice(20, 4));
            uint firstImageIndex = BinaryPrimitives.ReadUInt32BigEndian(rec0.Slice(108, 4));
            uint exthFlags = BinaryPrimitives.ReadUInt32BigEndian(rec0.Slice(128, 4));

            if (firstImageIndex == uint.MaxValue || firstImageIndex >= numRecords)
                return null;

            uint? coverOffset = null;
            uint? thumbOffset = null;
            int exthStart = checked(16 + (int)mobiHeaderLen);
            if ((exthFlags & 0x40) != 0 && exthStart + 12 <= rec0.Length && rec0.Slice(exthStart, 4).SequenceEqual("EXTH"u8))
            {
                uint exthLen = BinaryPrimitives.ReadUInt32BigEndian(rec0.Slice(exthStart + 4, 4));
                uint recordCount = BinaryPrimitives.ReadUInt32BigEndian(rec0.Slice(exthStart + 8, 4));
                int exthEnd = Math.Min(rec0.Length, exthStart + (int)Math.Min(exthLen, (uint)int.MaxValue));
                int pos = exthStart + 12;

                for (uint i = 0; i < recordCount && pos + 8 <= exthEnd; i++)
                {
                    uint tag = BinaryPrimitives.ReadUInt32BigEndian(rec0.Slice(pos, 4));
                    uint len = BinaryPrimitives.ReadUInt32BigEndian(rec0.Slice(pos + 4, 4));
                    if (len < 8 || pos + len > exthEnd)
                        break;

                    if (len == 12)
                    {
                        uint val = BinaryPrimitives.ReadUInt32BigEndian(rec0.Slice(pos + 8, 4));
                        if (tag == 201)
                            coverOffset = val;
                        else if (tag == 202)
                            thumbOffset = val;
                    }

                    pos += (int)len;
                }
            }

            if (coverOffset.HasValue && TryGetImageRecord(fileBytes, firstImageIndex, coverOffset.Value, numRecords, out byte[]? cover))
                return cover;

            if (thumbOffset.HasValue && TryGetImageRecord(fileBytes, firstImageIndex, thumbOffset.Value, numRecords, out byte[]? thumb))
                return thumb;

            uint scanEnd = Math.Min(numRecords, firstImageIndex + 8);
            for (uint idx = firstImageIndex; idx < scanEnd; idx++)
            {
                ReadOnlySpan<byte> span = GetRecordSpan(fileBytes, (int)idx, numRecords);
                if (IsSupportedImage(span))
                    return span.ToArray();
            }

            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OverflowException)
        {
            return null;
        }
    }

    private static bool TryGetImageRecord(
        byte[] fileBytes,
        uint firstImageIndex,
        uint offset,
        ushort numRecords,
        out byte[]? imageBytes)
    {
        imageBytes = null;
        ulong target = (ulong)firstImageIndex + offset;
        if (target >= numRecords)
            return false;

        ReadOnlySpan<byte> span = GetRecordSpan(fileBytes, (int)target, numRecords);
        if (!IsSupportedImage(span))
            return false;

        imageBytes = span.ToArray();
        return true;
    }

    private static ReadOnlySpan<byte> GetRecordSpan(byte[] fileBytes, int recordIndex, ushort numRecords)
    {
        int entryPos = 78 + (recordIndex * 8);
        uint start = BinaryPrimitives.ReadUInt32BigEndian(fileBytes.AsSpan(entryPos, 4));
        uint end = recordIndex + 1 < numRecords
            ? BinaryPrimitives.ReadUInt32BigEndian(fileBytes.AsSpan(entryPos + 8, 4))
            : (uint)fileBytes.Length;

        if (start >= fileBytes.Length || end <= start || end > fileBytes.Length)
            return [];

        return fileBytes.AsSpan((int)start, (int)(end - start));
    }

    private static bool IsSupportedImage(ReadOnlySpan<byte> data)
    {
        if (data.Length < 12)
            return false;

        // JPEG
        if (data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
            return true;

        // PNG
        if (data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47)
            return true;

        // GIF
        if (data[0] == 0x47 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x38)
            return true;

        // BMP
        if (data[0] == 0x42 && data[1] == 0x4D)
            return true;

        // WebP (RIFF....WEBP)
        return data[0] == 0x52 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x46
            && data[8] == 0x57 && data[9] == 0x45 && data[10] == 0x42 && data[11] == 0x50;
    }

    private static string DecodeRawml(byte[] rawmlBytes)
    {
        if (rawmlBytes.Length == 0)
            return string.Empty;

        ReadOnlySpan<byte> span = rawmlBytes;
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

    private static string FirstNonEmpty(params string?[] candidates)
    {
        foreach (string? value in candidates)
        {
            if (!string.IsNullOrWhiteSpace(value))
                return value.Trim();
        }

        return string.Empty;
    }

    [GeneratedRegex(
        @"<mbp:pagebreak\b[^>]*/?>|<div\b[^>]*class\s*=\s*[""'][^""']*mbp_pagebreak[^""']*[""'][^>]*>.*?</div>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex PageBreakRegex();
}
