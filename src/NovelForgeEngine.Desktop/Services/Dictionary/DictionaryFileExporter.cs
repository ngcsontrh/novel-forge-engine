using System.Text;
using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Services.Dictionary;

/// <summary>
/// Writes per-book <c>Names_&lt;title&gt;.txt</c> files compatible with <c>NovelForgeEngine.Cli</c>'s
/// <c>names*.txt</c> dictionary auto-reload scanner.
/// </summary>
internal sealed class DictionaryFileExporter : IDictionaryFileExporter
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private readonly string _dictionaryDirectory;

    /// <summary>
    /// Initializes a new instance of the <see cref="DictionaryFileExporter"/> class.
    /// </summary>
    /// <param name="dictionaryDirectory">Target directory scanned by the CLI sidecar.</param>
    public DictionaryFileExporter(string dictionaryDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dictionaryDirectory);
        _dictionaryDirectory = dictionaryDirectory;
    }

    /// <summary>
    /// Gets the portable dictionary folder under <see cref="AppContext.BaseDirectory"/> (<c>dictionary/</c>)
    /// and ensures it exists.
    /// </summary>
    /// <returns>Absolute path to the dictionary folder.</returns>
    public static string GetDefaultDictionaryDirectory()
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "dictionary");
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <inheritdoc />
    public string GetFilePath(string bookId, string bookTitle)
    {
        string safeName = SanitizeFileName(bookTitle, bookId);
        return Path.Combine(_dictionaryDirectory, $"Names_{safeName}.txt");
    }

    /// <inheritdoc />
    public Task<string?> SyncBookDictionaryAsync(
        string bookId,
        string bookTitle,
        IReadOnlyList<DictionaryEntryItem> entries,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bookId);
        ArgumentNullException.ThrowIfNull(entries);

        var snapshot = entries.Select(e => new DictionaryEntryItem(e.Source, e.Target)).ToList();
        return Task.Run<string?>(() =>
        {
            string path = GetFilePath(bookId, bookTitle);
            if (snapshot.Count == 0)
            {
                if (File.Exists(path))
                    File.Delete(path);
                return null;
            }

            Directory.CreateDirectory(_dictionaryDirectory);
            string content = DictionaryTextCodec.FormatRaw(snapshot);
            File.WriteAllText(path, content, Utf8NoBom);
            return path;
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task DeleteBookDictionaryAsync(
        string bookId,
        string bookTitle,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bookId);

        return Task.Run(() =>
        {
            string path = GetFilePath(bookId, bookTitle);
            if (File.Exists(path))
                File.Delete(path);
        }, cancellationToken);
    }

    private static string SanitizeFileName(string bookTitle, string fallbackId)
    {
        string raw = string.IsNullOrWhiteSpace(bookTitle) ? fallbackId : bookTitle.Trim();
        char[] invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(raw.Length);
        bool lastWasUnderscore = false;

        foreach (char ch in raw)
        {
            bool replace = char.IsWhiteSpace(ch) || Array.IndexOf(invalid, ch) >= 0;
            if (replace)
            {
                if (!lastWasUnderscore)
                {
                    sb.Append('_');
                    lastWasUnderscore = true;
                }
            }
            else
            {
                sb.Append(ch);
                lastWasUnderscore = false;
            }
        }

        string cleaned = sb.ToString().Trim('_');
        return string.IsNullOrWhiteSpace(cleaned) ? fallbackId.Trim() : cleaned;
    }
}
