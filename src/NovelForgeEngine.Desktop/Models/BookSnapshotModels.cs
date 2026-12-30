using System.IO.Compression;
using System.Text.Json;
using NovelForgeEngine.Desktop.Services.Sidecar;

namespace NovelForgeEngine.Desktop.Models;

/// <summary>
/// Serializable snapshot of a book's editable state stored with an edition history entry.
/// Binary covers and chapter <c>OrigContent</c> are excluded to keep SQLite history rows compact.
/// </summary>
/// <param name="BookId">Original book identifier.</param>
/// <param name="Title">Book title at snapshot time.</param>
/// <param name="Author">Book author at snapshot time.</param>
/// <param name="Language">ISO language code (<c>vi</c>, <c>zh</c>, <c>en</c>).</param>
/// <param name="Tags">Comma-separated tags.</param>
/// <param name="Description">Book synopsis.</param>
/// <param name="SourceFile">Original imported file name.</param>
/// <param name="ActiveChapterId">Identifier of the chapter open in the editor at snapshot time.</param>
/// <param name="Volumes">Ordered list of volumes.</param>
/// <param name="Chapters">Ordered list of chapters with edited/translated text.</param>
/// <param name="DictionaryEntries">Ordered list of translation dictionary entries.</param>
internal sealed record BookSnapshotDto(
    string BookId,
    string Title,
    string Author,
    string Language,
    string Tags,
    string Description,
    string SourceFile,
    string ActiveChapterId,
    IReadOnlyList<VolumeSnapshotDto> Volumes,
    IReadOnlyList<ChapterSnapshotDto> Chapters,
    IReadOnlyList<DictionaryEntrySnapshotDto> DictionaryEntries);

/// <summary>
/// Serializable snapshot of a volume item.
/// </summary>
/// <param name="Id">Volume identifier.</param>
/// <param name="Name">Display name.</param>
/// <param name="IsExpanded">Whether the volume was expanded in the TOC tree.</param>
internal sealed record VolumeSnapshotDto(string Id, string Name, bool IsExpanded);

/// <summary>
/// Serializable snapshot of a chapter item.
/// </summary>
/// <param name="Id">Chapter identifier.</param>
/// <param name="VolumeId">Owning volume identifier.</param>
/// <param name="IsSelected">Whether the chapter was checked for export/batch actions.</param>
/// <param name="Status">Chapter translation/edit status.</param>
/// <param name="OrigTitle">Original source title.</param>
/// <param name="TransTitle">Translated/edited title.</param>
/// <param name="TransContent">Translated/edited body.</param>
internal sealed record ChapterSnapshotDto(
    string Id,
    string VolumeId,
    bool IsSelected,
    ChapterStatus Status,
    string OrigTitle,
    string TransTitle,
    string TransContent);

/// <summary>
/// Serializable snapshot of a translation dictionary entry.
/// </summary>
/// <param name="Source">Source term.</param>
/// <param name="Target">Target translated term.</param>
internal sealed record DictionaryEntrySnapshotDto(string Source, string Target);

/// <summary>
/// Encodes and decodes <see cref="BookSnapshotDto"/> payloads using native .NET 11 Zstandard compression
/// and zero-reflection <see cref="DesktopJsonSerializerContext"/> serialization.
/// </summary>
internal static class BookSnapshotCodec
{
    /// <summary>
    /// Serializes a <see cref="BookSnapshotDto"/> to UTF-8 JSON and compresses it with Zstandard.
    /// </summary>
    /// <param name="snapshot">Snapshot payload to encode.</param>
    /// <returns>Zstandard-compressed byte array suitable for a SQLite <c>BLOB</c> column.</returns>
    public static byte[] Encode(BookSnapshotDto snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        using var ms = new MemoryStream();
        using (var zstd = new ZstandardStream(ms, CompressionLevel.Optimal, leaveOpen: true))
        {
            JsonSerializer.Serialize(zstd, snapshot, DesktopJsonSerializerContext.Default.BookSnapshotDto);
        }

        return ms.ToArray();
    }

    /// <summary>
    /// Decodes a snapshot from Zstandard-compressed bytes.
    /// </summary>
    /// <param name="compressedBytes">Zstandard-compressed UTF-8 JSON payload.</param>
    /// <returns>Decoded <see cref="BookSnapshotDto"/>, or <see langword="null"/> if absent or corrupt.</returns>
    public static BookSnapshotDto? Decode(byte[]? compressedBytes)
    {
        if (compressedBytes is not { Length: > 0 })
            return null;

        try
        {
            using var ms = new MemoryStream(compressedBytes, writable: false);
            using var zstd = new ZstandardStream(ms, CompressionMode.Decompress);
            return JsonSerializer.Deserialize(zstd, DesktopJsonSerializerContext.Default.BookSnapshotDto);
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException)
        {
            return null;
        }
    }
}
