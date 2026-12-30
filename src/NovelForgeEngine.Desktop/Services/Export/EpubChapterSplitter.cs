using System.Globalization;

namespace NovelForgeEngine.Desktop.Services.Export;

/// <summary>
/// Partitions chapters into one or more balanced EPUB parts, ported from <c>novel-forge</c>'s <c>split.ts</c>.
/// </summary>
internal static class EpubChapterSplitter
{
    /// <summary>
    /// Splits <paramref name="chapters"/> according to the requested split mode.
    /// </summary>
    /// <param name="chapters">Ordered chapters to export.</param>
    /// <param name="options">Export split options.</param>
    /// <returns>Ordered list of chapter partitions.</returns>
    public static IReadOnlyList<IReadOnlyList<ExportChapter>> SplitChaptersIntoParts(
        IReadOnlyList<ExportChapter> chapters,
        EpubExportOptions options)
    {
        ArgumentNullException.ThrowIfNull(chapters);
        ArgumentNullException.ThrowIfNull(options);

        if (chapters.Count == 0)
            return [];

        if (options.SplitMode == EpubSplitMode.None)
            return [chapters];

        var parts = new List<IReadOnlyList<ExportChapter>>();
        if (options.SplitMode == EpubSplitMode.Chapters)
        {
            int chunkSize = Math.Max(1, options.ChaptersPerPart);
            for (int index = 0; index < chapters.Count; index += chunkSize)
            {
                int count = Math.Min(chunkSize, chapters.Count - index);
                var slice = new ExportChapter[count];
                for (int i = 0; i < count; i++)
                    slice[i] = chapters[index + i];

                parts.Add(slice);
            }

            return parts;
        }

        int partCount = Math.Min(Math.Max(1, options.PartCount), chapters.Count);
        int baseSize = chapters.Count / partCount;
        int remainder = chapters.Count % partCount;
        int offset = 0;

        for (int index = 0; index < partCount; index++)
        {
            int size = baseSize + (index < remainder ? 1 : 0);
            var slice = new ExportChapter[size];
            for (int i = 0; i < size; i++)
                slice[i] = chapters[offset + i];

            parts.Add(slice);
            offset += size;
        }

        return parts;
    }

    /// <summary>
    /// Estimates the number of EPUB parts that will be generated for the given chapter count.
    /// </summary>
    /// <param name="totalChapters">Number of selected chapters.</param>
    /// <param name="options">Export split options.</param>
    public static int EstimatePartCount(int totalChapters, EpubExportOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (totalChapters <= 0)
            return 0;

        return options.SplitMode switch
        {
            EpubSplitMode.None => 1,
            EpubSplitMode.Chapters => (int)Math.Ceiling((double)totalChapters / Math.Max(1, options.ChaptersPerPart)),
            EpubSplitMode.Parts => Math.Min(Math.Max(1, options.PartCount), totalChapters),
            _ => 1,
        };
    }

    /// <summary>
    /// Formats a 1-based part number with zero-padding at least 2 digits wide.
    /// </summary>
    /// <param name="partNumber">1-based part number.</param>
    /// <param name="totalParts">Total number of parts.</param>
    public static string FormatPartNumber(int partNumber, int totalParts)
    {
        int width = Math.Max(2, totalParts.ToString(CultureInfo.InvariantCulture).Length);
        return partNumber.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0');
    }
}
