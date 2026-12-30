namespace NovelForgeEngine.Desktop.Services.Export;

/// <summary>
/// Builds EPUB 3 (No CSS) archives and plain-text ZIP archives off the UI thread.
/// </summary>
internal interface IEbookExportService
{
    /// <summary>
    /// Builds one or more EPUB 3 archives according to <paramref name="options"/>.
    /// </summary>
    /// <param name="metadata">Book metadata for OPF packaging.</param>
    /// <param name="chapters">Ordered chapters to include.</param>
    /// <param name="options">Optional export settings (defaults to <see cref="EpubExportOptions"/> defaults).</param>
    /// <param name="progress">Optional progress reporter invoked as <c>(partNumber, totalParts)</c>.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<IReadOnlyList<BuiltEpubPart>> BuildEpubPartsAsync(
        ExportBookMetadata metadata,
        IReadOnlyList<ExportChapter> chapters,
        EpubExportOptions? options = null,
        IProgress<(int PartNumber, int TotalParts)>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Builds a ZIP archive containing UTF-8 (no BOM) <c>.txt</c> files for each chapter.
    /// </summary>
    /// <param name="chapters">Ordered chapters to include.</param>
    /// <param name="compressionLevel">Compression level preset (1–9).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<byte[]> BuildTextArchiveAsync(
        IReadOnlyList<ExportChapter> chapters,
        int compressionLevel = 9,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Builds a single UTF-8 (no BOM) <c>.txt</c> file containing all chapters in order.
    /// </summary>
    /// <param name="metadata">Book metadata written as the file header.</param>
    /// <param name="chapters">Ordered chapters to include.</param>
    /// <param name="language">Book language code (<c>vi</c>, <c>en</c>, <c>zh</c>) for metadata labels.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<byte[]> BuildSingleTextFileAsync(
        ExportBookMetadata metadata,
        IReadOnlyList<ExportChapter> chapters,
        string language = "vi",
        CancellationToken cancellationToken = default);
}
