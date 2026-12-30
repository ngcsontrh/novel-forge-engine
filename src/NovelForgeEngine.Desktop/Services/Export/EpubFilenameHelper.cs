using System.Text.RegularExpressions;

namespace NovelForgeEngine.Desktop.Services.Export;

/// <summary>
/// Generates cross-platform sanitized filenames for exported EPUB and ZIP archives,
/// ported from <c>novel-forge</c>'s <c>filename.ts</c> and <c>textArchive.ts</c>.
/// </summary>
internal static partial class EpubFilenameHelper
{
    /// <summary>
    /// Strips illegal filesystem and control characters from a book title,
    /// falling back to the sanitized <paramref name="fallback"/> or <c>book</c>.
    /// </summary>
    /// <param name="title">Raw book title.</param>
    /// <param name="fallback">Optional fallback stem (e.g. source filename without extension).</param>
    /// <returns>Sanitized filename stem.</returns>
    public static string SafeBaseFilename(string? title, string? fallback = null)
    {
        string cleaned = SanitizeSegment(title);
        if (cleaned.Length > 0)
            return cleaned;

        string cleanedFallback = SanitizeSegment(fallback);
        return cleanedFallback.Length > 0 ? cleanedFallback : "book";
    }

    /// <summary>
    /// Returns the sanitized filename for a single-file EPUB export.
    /// </summary>
    /// <param name="title">Book title.</param>
    /// <param name="fallback">Optional fallback stem when <paramref name="title"/> is empty.</param>
    public static string SafeEpubFilename(string? title, string? fallback = null) =>
        $"{SafeBaseFilename(title, fallback)}.epub";

    /// <summary>
    /// Returns the sanitized filename for a single part of a split EPUB export.
    /// </summary>
    /// <param name="title">Book title.</param>
    /// <param name="partNumber">1-based part number.</param>
    /// <param name="totalParts">Total number of parts.</param>
    /// <param name="fallback">Optional fallback stem when <paramref name="title"/> is empty.</param>
    public static string SafePartFilename(string? title, int partNumber, int totalParts, string? fallback = null) =>
        totalParts <= 1
            ? SafeEpubFilename(title, fallback)
            : $"{SafeBaseFilename(title, fallback)} - {EpubChapterSplitter.FormatPartNumber(partNumber, totalParts)}.epub";

    /// <summary>
    /// Returns the sanitized filename for a ZIP text archive export.
    /// </summary>
    /// <param name="title">Book title.</param>
    /// <param name="fallback">Optional fallback stem when <paramref name="title"/> is empty.</param>
    public static string SafeZipFilename(string? title, string? fallback = null) =>
        $"{SafeBaseFilename(title, fallback)}.zip";

    /// <summary>
    /// Returns the sanitized filename for a single combined <c>.txt</c> export.
    /// </summary>
    /// <param name="title">Book title.</param>
    /// <param name="fallback">Optional fallback stem when <paramref name="title"/> is empty.</param>
    public static string SafeTxtFilename(string? title, string? fallback = null) =>
        $"{SafeBaseFilename(title, fallback)}.txt";

    /// <summary>
    /// Returns the numbered <c>.txt</c> entry filename for a chapter inside a ZIP text archive.
    /// Uses <c>0001.txt</c> when the sanitized chapter title is empty.
    /// </summary>
    /// <param name="index">0-based chapter index.</param>
    /// <param name="title">Chapter title.</param>
    public static string TextChapterFilename(int index, string? title)
    {
        string cleaned = SanitizeSegment(title);
        return cleaned.Length > 0
            ? $"{index + 1:D4} - {cleaned}.txt"
            : $"{index + 1:D4}.txt";
    }

    private static string SanitizeSegment(string? value) =>
        InvalidFilenameCharsRegex().Replace(value ?? string.Empty, string.Empty).Trim();

    [GeneratedRegex(@"[<>:""/\\|?*\p{Cc}]")]
    private static partial Regex InvalidFilenameCharsRegex();
}
