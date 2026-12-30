using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media.Imaging;
using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Services.Import;

/// <summary>
/// Registry-backed ebook import service that dispatches to format-specific importers
/// and builds text-only <see cref="BookProject"/> instances.
/// </summary>
internal sealed class EbookImportService : IEbookImportService
{
    private readonly Dictionary<string, IEbookFormatImporter> _importers;
    private readonly IReadOnlyList<string> _supportedExtensions;

    /// <summary>
    /// Initializes a new instance of the <see cref="EbookImportService"/> class with all built-in importers.
    /// </summary>
    public EbookImportService()
        : this(
            [
                new MobiEbookImporter(),
                new EpubEbookImporter(),
            ])
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="EbookImportService"/> class with custom importers.
    /// </summary>
    /// <param name="importers">Format importers to register.</param>
    public EbookImportService(IEnumerable<IEbookFormatImporter> importers)
    {
        ArgumentNullException.ThrowIfNull(importers);

        _importers = new Dictionary<string, IEbookFormatImporter>(StringComparer.OrdinalIgnoreCase);
        var extensions = new List<string>();
        foreach (var importer in importers)
        {
            foreach (string ext in importer.SupportedExtensions)
            {
                string normalized = ext.StartsWith('.') ? ext.ToLowerInvariant() : $".{ext.ToLowerInvariant()}";
                if (_importers.TryAdd(normalized, importer))
                    extensions.Add(normalized);
            }
        }

        _supportedExtensions = extensions;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> SupportedExtensions => _supportedExtensions;

    /// <inheritdoc />
    public bool CanImport(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return false;

        string ext = Path.GetExtension(filePath);
        return !string.IsNullOrEmpty(ext) && _importers.ContainsKey(ext);
    }

    /// <inheritdoc />
    public async Task<BookProject> ImportBookAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new EbookImportException("Đường dẫn tệp ebook không hợp lệ.");

        string ext = Path.GetExtension(filePath);
        if (string.IsNullOrEmpty(ext) || !_importers.TryGetValue(ext, out var importer))
        {
            string supported = string.Join(", ", _supportedExtensions);
            throw new EbookImportException($"Định dạng '{ext}' chưa được hỗ trợ. Hỗ trợ: {supported}.");
        }

        var imported = await importer.ImportAsync(filePath, cancellationToken).ConfigureAwait(false);
        return await Task.Run(() => MapToBookProject(imported), cancellationToken).ConfigureAwait(false);
    }

    private static BookProject MapToBookProject(ImportedEbook imported)
    {
        string stamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
        var volumes = new ObservableCollection<VolumeItem>();
        var chapters = new ObservableCollection<ChapterItem>();

        int volumeIndex = 1;
        int chapterIndex = 1;
        foreach (var importedVol in imported.Volumes)
        {
            if (importedVol.Chapters.Count == 0)
                continue;

            string volId = $"v{stamp}_{volumeIndex}";
            volumes.Add(new VolumeItem(volId, importedVol.Name, isExpanded: true));
            volumeIndex++;

            foreach (var importedCh in importedVol.Chapters)
            {
                string chId = $"c{stamp}_{chapterIndex}";
                var chapter = new ChapterItem(
                    id: chId,
                    volumeId: volId,
                    isSelected: true,
                    status: ChapterStatus.Untranslated,
                    origTitle: importedCh.Title,
                    origContent: importedCh.Content,
                    transTitle: importedCh.Title,
                    transContent: importedCh.Content);
                chapters.Add(chapter);
                chapterIndex++;
            }
        }

        if (chapters.Count == 0)
            throw new EbookImportException($"Tệp {imported.SourceFileName} không chứa nội dung văn bản.");

        chapters[0].IsActive = true;

        bool hasCover = imported.CoverBytes is { Length: > 0 };
        Bitmap? coverBitmap = hasCover ? TryDecodeBitmap(imported.CoverBytes) : null;
        int coverWidth = coverBitmap?.PixelSize.Width ?? 0;
        int coverHeight = coverBitmap?.PixelSize.Height ?? 0;

        return new BookProject(
            id: $"b{stamp}",
            title: imported.Title,
            author: imported.Author,
            language: imported.Language,
            tags: imported.Tags,
            description: imported.Description,
            sourceFile: imported.SourceFileName,
            updatedDisplay: "Vừa xong",
            updatedTimestamp: DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            displayChapterCount: chapters.Count,
            hasCover: hasCover,
            coverBitmap: coverBitmap,
            volumes: volumes,
            chapters: chapters,
            activeChapterId: chapters[0].Id,
            coverBytes: imported.CoverBytes,
            coverWidth: coverWidth,
            coverHeight: coverHeight,
            originalCoverBytes: imported.CoverBytes,
            originalCoverWidth: coverWidth,
            originalCoverHeight: coverHeight);
    }

    private static Bitmap? TryDecodeBitmap(byte[]? bytes)
    {
        if (bytes is not { Length: > 0 })
            return null;

        try
        {
            using var ms = new MemoryStream(bytes, writable: false);
            return new Bitmap(ms);
        }
        catch
        {
            // Headless unit tests without Avalonia Skia platform still retain CoverBytes and HasCover.
            return null;
        }
    }
}
