namespace NovelForgeEngine.Desktop.Services.Export;

/// <summary>
/// Controls how exported chapters are partitioned across EPUB files.
/// </summary>
internal enum EpubSplitMode
{
    /// <summary>Export all selected chapters into a single EPUB file.</summary>
    None,

    /// <summary>Split into multiple EPUB files with a fixed number of chapters per part.</summary>
    Chapters,

    /// <summary>Split into a target number of balanced EPUB parts.</summary>
    Parts,
}

/// <summary>
/// Configuration options for EPUB 3 export, matching <c>novel-forge</c>.
/// </summary>
/// <param name="Language">Document language code (<c>vi</c>, <c>en</c>, or <c>zh</c>).</param>
/// <param name="IncludeCover">Whether to embed the book cover image.</param>
/// <param name="CompressCover">Whether to resize and re-encode the cover image as JPEG.</param>
/// <param name="CoverMaxWidth">Maximum cover width in pixels (clamped to 200–2000).</param>
/// <param name="CoverQuality">JPEG quality percentage (clamped to 30–95).</param>
/// <param name="CompressionLevel">DEFLATE compression level (1–9).</param>
/// <param name="SplitMode">How to split chapters across output EPUB files.</param>
/// <param name="ChaptersPerPart">Number of chapters per part when <see cref="SplitMode"/> is <see cref="EpubSplitMode.Chapters"/>.</param>
/// <param name="PartCount">Target number of parts when <see cref="SplitMode"/> is <see cref="EpubSplitMode.Parts"/>.</param>
internal sealed record EpubExportOptions(
    string Language = "vi",
    bool IncludeCover = true,
    bool CompressCover = true,
    int CoverMaxWidth = 600,
    int CoverQuality = 70,
    int CompressionLevel = 9,
    EpubSplitMode SplitMode = EpubSplitMode.None,
    int ChaptersPerPart = 500,
    int PartCount = 2)
{
    /// <summary>
    /// Returns a copy of these options clamped to supported bounds.
    /// </summary>
    public EpubExportOptions Normalize()
    {
        string normalizedLang = Language.Trim().ToLowerInvariant() switch
        {
            "en" => "en",
            "zh" => "zh",
            _ => "vi",
        };

        return this with
        {
            Language = normalizedLang,
            CoverMaxWidth = Math.Clamp(CoverMaxWidth, 200, 2000),
            CoverQuality = Math.Clamp(CoverQuality, 30, 95),
            CompressionLevel = Math.Clamp(CompressionLevel, 1, 9),
            ChaptersPerPart = Math.Clamp(ChaptersPerPart, 1, 50_000),
            PartCount = Math.Clamp(PartCount, 2, 100),
        };
    }
}

/// <summary>
/// Book metadata embedded into the EPUB 3 OPF package document.
/// </summary>
/// <param name="Title">Book title.</param>
/// <param name="Author">Book author.</param>
/// <param name="Tags">Comma-separated subject tags.</param>
/// <param name="Description">Book synopsis.</param>
/// <param name="SourceUrl">Original source URL or identifier string.</param>
/// <param name="CoverBytes">Raw cover image bytes, if available.</param>
internal sealed record ExportBookMetadata(
    string Title,
    string Author,
    string Tags,
    string Description,
    string SourceUrl,
    byte[]? CoverBytes);

/// <summary>
/// A single chapter prepared for export.
/// </summary>
/// <param name="VolumeTitle">Owning volume title.</param>
/// <param name="Title">Resolved chapter title (translated if available, otherwise original).</param>
/// <param name="Content">Resolved chapter plain-text body.</param>
internal sealed record ExportChapter(string VolumeTitle, string Title, string Content);

/// <summary>
/// Represents one generated EPUB archive part.
/// </summary>
/// <param name="Data">Raw EPUB ZIP archive bytes.</param>
/// <param name="Filename">Sanitized output filename.</param>
/// <param name="PartNumber">1-based part number.</param>
/// <param name="TotalParts">Total number of generated parts.</param>
/// <param name="ChapterCount">Number of chapters contained in this part.</param>
internal sealed record BuiltEpubPart(
    byte[] Data,
    string Filename,
    int PartNumber,
    int TotalParts,
    int ChapterCount);

/// <summary>
/// Encoded cover image asset ready to be written into an EPUB archive.
/// </summary>
/// <param name="Data">Raw encoded image bytes.</param>
/// <param name="Extension">File extension without leading dot (e.g. <c>jpg</c>, <c>png</c>).</param>
/// <param name="MediaType">MIME type (e.g. <c>image/jpeg</c>).</param>
internal sealed record CoverAsset(byte[] Data, string Extension, string MediaType);

/// <summary>
/// Represents a chapter assigned an OPF manifest ID and filename.
/// </summary>
/// <param name="Id">OPF manifest item ID (e.g. <c>chapter-1</c>).</param>
/// <param name="File">XHTML filename inside <c>OEBPS/</c>.</param>
/// <param name="VolumeTitle">Owning volume title.</param>
/// <param name="Title">Chapter title.</param>
/// <param name="Content">Chapter body text.</param>
internal sealed record EpubChapterEntry(
    string Id,
    string File,
    string VolumeTitle,
    string Title,
    string Content);

/// <summary>
/// Represents a volume grouping chapters for the EPUB 3 navigation document.
/// </summary>
/// <param name="Title">Volume title.</param>
/// <param name="Chapters">Ordered chapters belonging to this volume.</param>
internal sealed record EpubVolumeEntry(string Title, IReadOnlyList<EpubChapterEntry> Chapters);

/// <summary>
/// Result of cropping a cover image to the Kindle 1:1.6 aspect ratio.
/// </summary>
/// <param name="Data">Encoded JPEG bytes (or original bytes when unchanged).</param>
/// <param name="Width">Resulting image width in pixels.</param>
/// <param name="Height">Resulting image height in pixels.</param>
/// <param name="WasModified"><see langword="true"/> when the image was cropped and re-encoded.</param>
internal sealed record CroppedCoverResult(byte[] Data, int Width, int Height, bool WasModified);
