using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Services.Import;

/// <summary>
/// Coordinates registered format importers to turn local ebook files into text-only <see cref="BookProject"/> instances.
/// </summary>
internal interface IEbookImportService
{
    /// <summary>
    /// Gets all supported lowercase file extensions across registered importers.
    /// </summary>
    IReadOnlyList<string> SupportedExtensions { get; }

    /// <summary>
    /// Determines whether the specified file path has a supported ebook extension.
    /// </summary>
    /// <param name="filePath">Path or file name to inspect.</param>
    /// <returns><see langword="true"/> if an importer is registered for the extension.</returns>
    bool CanImport(string filePath);

    /// <summary>
    /// Imports an ebook file from disk and builds a text-only <see cref="BookProject"/> with the editable pane pre-filled.
    /// </summary>
    /// <param name="filePath">Path to the ebook file.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The imported <see cref="BookProject"/>.</returns>
    Task<BookProject> ImportBookAsync(string filePath, CancellationToken cancellationToken = default);
}
