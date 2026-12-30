using System.Text.Json.Serialization;
using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Services.Sidecar;

/// <summary>
/// Source-generated JSON serialization context for CLI sidecar protocol DTOs (zero reflection).
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
// Protocol
[JsonSerializable(typeof(SidecarRequest))]
[JsonSerializable(typeof(SidecarResponse))]
[JsonSerializable(typeof(SidecarEvent))]
[JsonSerializable(typeof(SidecarError))]
[JsonSerializable(typeof(CancelParamsDto))]
// Shared
[JsonSerializable(typeof(GlossaryItemDto))]
[JsonSerializable(typeof(LanguagePairDto))]
[JsonSerializable(typeof(ModelInfoDto))]
// System & Dictionary
[JsonSerializable(typeof(HealthResultDto))]
[JsonSerializable(typeof(ModelsResultDto))]
[JsonSerializable(typeof(DictionaryStatusResultDto))]
// Translate
[JsonSerializable(typeof(TranslateParamsDto))]
[JsonSerializable(typeof(TranslateResultDto))]
[JsonSerializable(typeof(ChapterRequestDto))]
[JsonSerializable(typeof(ChapterResponseDto))]
[JsonSerializable(typeof(BatchTranslateParamsDto))]
[JsonSerializable(typeof(BatchTranslateResultDto))]
// Download
[JsonSerializable(typeof(DownloadModelParamsDto))]
[JsonSerializable(typeof(DownloadProgressEventDto))]
[JsonSerializable(typeof(DownloadModelResultDto))]
// History Snapshots
[JsonSerializable(typeof(BookSnapshotDto))]
[JsonSerializable(typeof(VolumeSnapshotDto))]
[JsonSerializable(typeof(ChapterSnapshotDto))]
[JsonSerializable(typeof(DictionaryEntrySnapshotDto))]
internal sealed partial class DesktopJsonSerializerContext : JsonSerializerContext;
