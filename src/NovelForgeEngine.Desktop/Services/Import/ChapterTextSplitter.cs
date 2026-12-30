using System.Text.RegularExpressions;

namespace NovelForgeEngine.Desktop.Services.Import;

/// <summary>
/// Splits plain-text novel content into volumes and chapters using Vietnamese, English, and Chinese heading patterns.
/// </summary>
internal static partial class ChapterTextSplitter
{
    /// <summary>
    /// Default volume title matching <c>novel-forge</c>'s EPUB importer.
    /// </summary>
    internal const string DefaultVolumeName = "Nội dung";

    private const int MaxHeadingLength = 120;

    /// <summary>
    /// Splits normalized plain text into ordered volumes and chapters.
    /// </summary>
    /// <param name="plainText">Plain-text novel body.</param>
    /// <param name="defaultChapterTitle">Fallback chapter title when no heading is detected.</param>
    /// <returns>At least one volume when <paramref name="plainText"/> contains non-whitespace text; otherwise empty.</returns>
    public static IReadOnlyList<ImportedVolume> Split(string plainText, string defaultChapterTitle = "Chương 1")
    {
        string normalized = HtmlToPlainTextConverter.NormalizePlainText(plainText);
        if (string.IsNullOrEmpty(normalized))
            return [];

        string[] lines = normalized.Split('\n');
        var volumes = new List<VolumeBuffer>();
        VolumeBuffer? currentVolume = null;
        string? currentChapterTitle = null;
        var currentLines = new List<string>();
        bool foundAnyHeading = false;

        void FlushChapter()
        {
            string body = HtmlToPlainTextConverter.NormalizePlainText(string.Join('\n', currentLines));
            currentLines.Clear();

            if (string.IsNullOrEmpty(body) && string.IsNullOrEmpty(currentChapterTitle))
                return;

            string title = string.IsNullOrWhiteSpace(currentChapterTitle)
                ? (string.IsNullOrWhiteSpace(defaultChapterTitle) ? "Chương 1" : defaultChapterTitle.Trim())
                : currentChapterTitle;

            if (string.IsNullOrEmpty(body))
                return;

            currentVolume ??= CreateVolume(volumes, DefaultVolumeName);
            currentVolume.Chapters.Add(new ImportedChapter(title, body));
            currentChapterTitle = null;
        }

        foreach (string rawLine in lines)
        {
            string trimmed = rawLine.Trim();
            if (trimmed.Length > 0 && trimmed.Length <= MaxHeadingLength)
            {
                if (IsVolumeHeading(trimmed))
                {
                    foundAnyHeading = true;
                    FlushChapter();
                    currentVolume = CreateVolume(volumes, trimmed);
                    continue;
                }

                if (IsChapterHeading(trimmed))
                {
                    foundAnyHeading = true;
                    FlushChapter();
                    currentChapterTitle = trimmed;
                    continue;
                }
            }

            currentLines.Add(rawLine);
        }

        FlushChapter();

        if (!foundAnyHeading || volumes.Count == 0)
        {
            string fallbackTitle = string.IsNullOrWhiteSpace(defaultChapterTitle) ? "Chương 1" : defaultChapterTitle.Trim();
            return
            [
                new ImportedVolume(
                    DefaultVolumeName,
                    [new ImportedChapter(fallbackTitle, normalized)]),
            ];
        }

        var result = new List<ImportedVolume>(volumes.Count);
        foreach (var vol in volumes)
        {
            if (vol.Chapters.Count > 0)
                result.Add(new ImportedVolume(vol.Name, vol.Chapters));
        }

        if (result.Count == 0)
        {
            string fallbackTitle = string.IsNullOrWhiteSpace(defaultChapterTitle) ? "Chương 1" : defaultChapterTitle.Trim();
            return
            [
                new ImportedVolume(
                    DefaultVolumeName,
                    [new ImportedChapter(fallbackTitle, normalized)]),
            ];
        }

        return result;
    }

    /// <summary>
    /// Normalizes a raw metadata language tag or infers <c>zh</c>/<c>vi</c> from sample text.
    /// </summary>
    /// <param name="rawLanguage">Language tag from ebook metadata.</param>
    /// <param name="sampleText">Sample plain text for CJK heuristic detection.</param>
    /// <returns>One of <c>zh</c>, <c>en</c>, or <c>vi</c>.</returns>
    public static string NormalizeLanguage(string? rawLanguage, string sampleText)
    {
        if (!string.IsNullOrWhiteSpace(rawLanguage))
        {
            string lang = rawLanguage.Trim().ToLowerInvariant();
            if (lang.StartsWith("zh", StringComparison.Ordinal)
                || lang.Equals("chi", StringComparison.Ordinal)
                || lang.Equals("zho", StringComparison.Ordinal)
                || lang.Equals("cmn", StringComparison.Ordinal))
            {
                return "zh";
            }

            if (lang.StartsWith("en", StringComparison.Ordinal)
                || lang.Equals("eng", StringComparison.Ordinal))
            {
                return "en";
            }

            if (lang.StartsWith("vi", StringComparison.Ordinal)
                || lang.Equals("vie", StringComparison.Ordinal))
            {
                return "vi";
            }
        }

        if (!string.IsNullOrEmpty(sampleText))
        {
            int cjkCount = 0;
            int nonSpaceCount = 0;
            int limit = Math.Min(sampleText.Length, 4000);
            for (int i = 0; i < limit; i++)
            {
                char ch = sampleText[i];
                if (char.IsWhiteSpace(ch))
                    continue;

                nonSpaceCount++;
                if (ch is >= '\u4E00' and <= '\u9FFF')
                    cjkCount++;
            }

            if (cjkCount >= 10 || (nonSpaceCount > 0 && (double)cjkCount / nonSpaceCount > 0.15))
                return "zh";
        }

        return "vi";
    }

    /// <summary>
    /// Derives a fallback book title from the file name without extension.
    /// </summary>
    /// <param name="filePath">Source ebook path.</param>
    /// <returns>File name without extension.</returns>
    public static string SanitizeTitleFromFileName(string filePath) =>
        Path.GetFileNameWithoutExtension(filePath).Trim();

    private static VolumeBuffer CreateVolume(List<VolumeBuffer> volumes, string name)
    {
        var buffer = new VolumeBuffer(name);
        volumes.Add(buffer);
        return buffer;
    }

    private static bool IsVolumeHeading(string line) => VolumeHeadingRegex().IsMatch(line);

    private static bool IsChapterHeading(string line) => ChapterHeadingRegex().IsMatch(line);

    [GeneratedRegex(
        @"^(?:(?:quyển|tập)\s+[0-9ivxlcdm]+|volume\s+[0-9ivxlcdm]+|book\s+[0-9ivxlcdm]+|part\s+[0-9ivxlcdm]+|第[一二三四五六七八九十百千万零〇\d]+[卷部篇册])(?:\s*[:.\-—–·]\s*.+|\s+.+)?$",
        RegexOptions.IgnoreCase)]
    private static partial Regex VolumeHeadingRegex();

    [GeneratedRegex(
        @"^(?:(?:chương|hồi|tiết)\s+[0-9ivxlcdm]+|chapter\s+[0-9ivxlcdm]+|prologue|epilogue|lời\s+mở\s+đầu|ngoại\s+truyện|第[一二三四五六七八九十百千万零〇\d]+[章回节话幕]|番外|楔子|序章)(?:\s*[:.\-—–·]\s*.+|\s+.+)?$",
        RegexOptions.IgnoreCase)]
    private static partial Regex ChapterHeadingRegex();

    private sealed class VolumeBuffer(string name)
    {
        public string Name { get; } = name;

        public List<ImportedChapter> Chapters { get; } = [];
    }
}
