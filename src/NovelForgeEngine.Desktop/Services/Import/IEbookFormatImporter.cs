namespace NovelForgeEngine.Desktop.Services.Import;

/// <summary>
/// Defines a format-specific ebook importer that extracts metadata and plain-text chapters only.
/// </summary>
internal interface IEbookFormatImporter
{
    /// <summary>
    /// Gets the supported lowercase file extensions including the leading dot (e.g. <c>.mobi</c>).
    /// </summary>
    IReadOnlyList<string> SupportedExtensions { get; }

    /// <summary>
    /// Imports an ebook from disk and extracts its metadata and plain-text content.
    /// </summary>
    /// <param name="filePath">Absolute or relative path to the ebook file.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The extracted text-only ebook model.</returns>
    Task<ImportedEbook> ImportAsync(string filePath, CancellationToken cancellationToken = default);
}
