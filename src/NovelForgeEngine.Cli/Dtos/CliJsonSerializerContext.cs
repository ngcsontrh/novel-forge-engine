using System.Text.Json.Serialization;

namespace NovelForgeEngine.Cli.Dtos;

/// <summary>
/// NativeAOT JSON source generation context for all CLI sidecar protocol and payload DTOs.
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
[JsonSerializable(typeof(CancelResultDto))]
[JsonSerializable(typeof(ShutdownResultDto))]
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
internal sealed partial class CliJsonSerializerContext : JsonSerializerContext;
