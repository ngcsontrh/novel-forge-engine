using System.Text.Json.Serialization;

namespace NovelForgeEngine.API.Dtos;

/// <summary>
/// NativeAOT JSON source generation context for all API request and response DTOs.
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
// Common
[JsonSerializable(typeof(ApiError))]
// System
[JsonSerializable(typeof(HealthResponse))]
[JsonSerializable(typeof(ModelsResponse))]
// Translate
[JsonSerializable(typeof(TranslateRequestDto))]
[JsonSerializable(typeof(TranslateResponseDto))]
[JsonSerializable(typeof(BatchTranslateRequestDto))]
[JsonSerializable(typeof(BatchTranslateResponseDto))]
// Dictionary
[JsonSerializable(typeof(DictionaryStatusResponseDto))]
[JsonSerializable(typeof(ExtractDictionaryRequestDto))]
[JsonSerializable(typeof(ExtractDictionaryResponseDto))]
[JsonSerializable(typeof(BatchExtractDictionaryRequestDto))]
[JsonSerializable(typeof(BatchExtractDictionaryResponseDto))]
internal sealed partial class AppJsonSerializerContext : JsonSerializerContext;
