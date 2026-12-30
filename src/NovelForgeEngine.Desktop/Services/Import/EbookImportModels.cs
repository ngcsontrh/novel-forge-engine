namespace NovelForgeEngine.Desktop.Services.Import;

/// <summary>
/// Represents a single plain-text chapter extracted from an ebook file.
/// </summary>
/// <param name="Title">Extracted chapter title.</param>
/// <param name="Content">Plain-text chapter body with markup and images removed.</param>
internal sealed record ImportedChapter(string Title, string Content);

/// <summary>
/// Represents a volume (quyển) grouping extracted chapters.
/// </summary>
/// <param name="Name">Volume display name.</param>
/// <param name="Chapters">Ordered chapters belonging to the volume.</param>
internal sealed record ImportedVolume(string Name, IReadOnlyList<ImportedChapter> Chapters);

/// <summary>
/// Represents the text-only representation of an imported ebook across any supported format.
/// </summary>
/// <param name="Title">Book title metadata (or sanitized file name fallback).</param>
/// <param name="Author">Author metadata (or fallback label).</param>
/// <param name="Language">Normalized ISO language code (<c>vi</c>, <c>zh</c>, or <c>en</c>).</param>
/// <param name="Tags">Comma-separated subject/tag metadata extracted from the ebook.</param>
/// <param name="Description">Plain-text book description/annotation.</param>
/// <param name="SourceFileName">Original file name including extension.</param>
/// <param name="Volumes">Ordered volumes containing plain-text chapters.</param>
/// <param name="CoverBytes">Optional raw cover image bytes extracted from the ebook.</param>
internal sealed record ImportedEbook(
    string Title,
    string Author,
    string Language,
    string Tags,
    string Description,
    string SourceFileName,
    IReadOnlyList<ImportedVolume> Volumes,
    byte[]? CoverBytes = null);

/// <summary>
/// Exception thrown when an ebook file cannot be read, is DRM-protected, or has an unsupported format.
/// </summary>
internal sealed class EbookImportException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EbookImportException"/> class.
    /// </summary>
    /// <param name="message">Human-readable error message.</param>
    public EbookImportException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="EbookImportException"/> class.
    /// </summary>
    /// <param name="message">Human-readable error message.</param>
    /// <param name="innerException">Underlying cause of the failure.</param>
    public EbookImportException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
