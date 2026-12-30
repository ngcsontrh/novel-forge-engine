using System.Text.Json;

namespace NovelForgeEngine.Desktop.Services.Sidecar;

/// <summary>
/// Outgoing JSON Lines sidecar request sent over <c>stdin</c>.
/// </summary>
/// <param name="Id">Caller-assigned identifier echoed back in the response for multiplexing.</param>
/// <param name="Method">Sidecar command method name (e.g. <c>health</c>, <c>models</c>, <c>shutdown</c>).</param>
/// <param name="Params">Optional JSON payload containing method parameters.</param>
internal sealed record SidecarRequest(
    string Id,
    string Method,
    JsonElement? Params = null);

/// <summary>
/// Incoming JSON Lines sidecar response received on <c>stdout</c>.
/// </summary>
/// <param name="Id">Request identifier echoed from the corresponding <see cref="SidecarRequest"/>.</param>
/// <param name="Ok"><c>true</c> if the request succeeded; otherwise, <c>false</c>.</param>
/// <param name="Result">Optional result payload when <paramref name="Ok"/> is <c>true</c>.</param>
/// <param name="Error">Optional error payload when <paramref name="Ok"/> is <c>false</c>.</param>
internal sealed record SidecarResponse(
    string? Id,
    bool Ok,
    JsonElement? Result = null,
    SidecarError? Error = null);

/// <summary>
/// Streaming server-to-client event emitted by the CLI sidecar on <c>stdout</c>.
/// </summary>
/// <param name="Id">Identifier of the request that produced this event.</param>
/// <param name="Event">Machine-readable event name (e.g. <c>download_progress</c>).</param>
/// <param name="Data">Serialized event payload.</param>
internal sealed record SidecarEvent(
    string? Id,
    string Event,
    JsonElement Data);

/// <summary>
/// Structured error details returned when a sidecar request fails.
/// </summary>
/// <param name="Code">Machine-readable error code.</param>
/// <param name="Message">Human-readable error description.</param>
internal sealed record SidecarError(string Code, string Message);

/// <summary>
/// Parameters for the <c>cancel</c> control command.
/// </summary>
/// <param name="TargetId">Identifier of the in-flight request to cancel.</param>
internal sealed record CancelParamsDto(string TargetId);

/// <summary>
/// Supported translation language pair for a model.
/// </summary>
/// <param name="Source">ISO 639-1 source language code (e.g. <c>zh</c>).</param>
/// <param name="Target">ISO 639-1 target language code (e.g. <c>vi</c>).</param>
internal sealed record LanguagePairDto(string Source, string Target);

/// <summary>
/// Status details for an available translation model variant.
/// </summary>
/// <param name="Id">Model identifier (e.g. <c>hachimi60</c>).</param>
/// <param name="Dtype">ONNX precision/quantization (e.g. <c>int8</c> or <c>fp32</c>).</param>
/// <param name="Name">Human-readable model name.</param>
/// <param name="Available"><c>true</c> if all required ONNX and tokenizer files exist on disk.</param>
/// <param name="Loaded"><c>true</c> if the model is currently loaded in memory.</param>
/// <param name="SupportedPairs">Language pairs supported by this model.</param>
internal sealed record ModelInfoDto(
    string Id,
    string Dtype,
    string Name,
    bool Available,
    bool Loaded,
    IReadOnlyList<LanguagePairDto> SupportedPairs);

/// <summary>
/// Result payload for the <c>health</c> method.
/// </summary>
/// <param name="Ok"><c>true</c> when the sidecar is healthy and accepting requests.</param>
/// <param name="DefaultModel">Configured default model identifier.</param>
/// <param name="DefaultDtype">Configured default ONNX precision/quantization.</param>
/// <param name="InferenceLoadedModels">Canonical identifiers of ONNX models currently loaded in memory.</param>
/// <param name="Models">Models currently available on disk in the configured models directory.</param>
internal sealed record HealthResultDto(
    bool Ok,
    string DefaultModel,
    string DefaultDtype,
    IReadOnlyList<string> InferenceLoadedModels,
    IReadOnlyList<ModelInfoDto> Models);

/// <summary>
/// Result payload for the <c>models</c> method.
/// </summary>
/// <param name="Models">List of models currently available in the configured models directory.</param>
internal sealed record ModelsResultDto(IReadOnlyList<ModelInfoDto> Models);

/// <summary>
/// Result payload describing the external dictionary directory state for the <c>dictionary</c> method.
/// </summary>
/// <param name="Available"><c>true</c> if a dictionary folder was found on disk.</param>
/// <param name="EntryCount">Total number of unique <c>source=target</c> entries currently loaded.</param>
/// <param name="Files">Ordered list of loaded <c>names*.txt</c> dictionary file names.</param>
internal sealed record DictionaryStatusResultDto(
    bool Available,
    int EntryCount,
    IReadOnlyList<string> Files);

/// <summary>
/// Represents a glossary term mapping supplied in translation sidecar requests.
/// </summary>
/// <param name="Source">Source-language term to match.</param>
/// <param name="Target">Target-language replacement text.</param>
/// <param name="Category">Optional term category label (e.g. <c>term</c>, <c>character</c>).</param>
/// <param name="Enabled">Whether this entry is active during translation.</param>
internal sealed record GlossaryItemDto(
    string Source,
    string Target,
    string Category = "term",
    bool Enabled = true);

/// <summary>
/// Parameters for the <c>translate</c> method.
/// </summary>
/// <param name="Text">Source Chinese text to translate.</param>
/// <param name="Title">Optional title to translate alongside the text.</param>
/// <param name="Model">Optional target model identifier; defaults to the configured default model.</param>
/// <param name="Dtype">Optional ONNX precision (<c>fp32</c> or <c>int8</c>); defaults to the configured default dtype.</param>
/// <param name="Glossary">Optional glossary entries for custom term replacement.</param>
internal sealed record TranslateParamsDto(
    string Text,
    string? Title = null,
    string? Model = null,
    string? Dtype = null,
    IReadOnlyList<GlossaryItemDto>? Glossary = null);

/// <summary>
/// Result payload for the <c>translate</c> method.
/// </summary>
/// <param name="Model">Model identifier used for translation.</param>
/// <param name="Translation">Translated Vietnamese text.</param>
/// <param name="ElapsedMs">Elapsed translation time in milliseconds.</param>
/// <param name="Title">Translated title, if a source title was provided.</param>
internal sealed record TranslateResultDto(
    string Model,
    string Translation,
    long ElapsedMs,
    string? Title = null);

/// <summary>
/// Individual chapter input item within a batch translation request.
/// </summary>
/// <param name="Id">Caller-supplied chapter identifier echoed back in the response.</param>
/// <param name="Text">Chapter body text to translate.</param>
/// <param name="Title">Optional chapter title to translate alongside the body.</param>
internal sealed record ChapterRequestDto(
    string Id,
    string Text,
    string? Title = null);

/// <summary>
/// Individual translated chapter result within a batch translation response.
/// </summary>
/// <param name="Id">Caller-supplied chapter identifier echoed back in the response.</param>
/// <param name="Title">Translated chapter title, if a source title was provided.</param>
/// <param name="Translation">Translated chapter body text.</param>
internal sealed record ChapterResponseDto(
    string Id,
    string? Title,
    string Translation);

/// <summary>
/// Parameters for the <c>translate_batch</c> method.
/// </summary>
/// <param name="Chapters">Ordered list of chapters to translate (up to 10 per request).</param>
/// <param name="Model">Optional target model identifier.</param>
/// <param name="Dtype">Optional ONNX precision (<c>fp32</c> or <c>int8</c>).</param>
/// <param name="Glossary">Optional glossary entries applied across all chapters.</param>
internal sealed record BatchTranslateParamsDto(
    IReadOnlyList<ChapterRequestDto> Chapters,
    string? Model = null,
    string? Dtype = null,
    IReadOnlyList<GlossaryItemDto>? Glossary = null);

/// <summary>
/// Result payload for the <c>translate_batch</c> method.
/// </summary>
/// <param name="Model">Model identifier used for translation.</param>
/// <param name="Chapters">Ordered list of translated chapter results.</param>
/// <param name="ElapsedMs">Total elapsed translation time in milliseconds.</param>
internal sealed record BatchTranslateResultDto(
    string Model,
    IReadOnlyList<ChapterResponseDto> Chapters,
    long ElapsedMs);

/// <summary>
/// Parameters for the <c>download_model</c> method.
/// </summary>
/// <param name="Model">Target model preset (<c>hachimi60</c> or <c>hachimi40</c>); defaults to the configured default model.</param>
/// <param name="Dtype">Target ONNX precision (<c>fp32</c> or <c>int8</c>); defaults to the configured default dtype.</param>
/// <param name="Revision">Hugging Face branch, tag, or commit hash; defaults to <c>main</c>.</param>
/// <param name="HfToken">Optional Hugging Face bearer token for gated or rate-limited downloads.</param>
/// <param name="Force">Whether to re-download files even if they already exist with matching size.</param>
internal sealed record DownloadModelParamsDto(
    string? Model = null,
    string? Dtype = null,
    string? Revision = null,
    string? HfToken = null,
    bool Force = false);

/// <summary>
/// Progress payload emitted via <c>download_progress</c> events during <c>download_model</c>.
/// </summary>
/// <param name="Model">Target model preset being downloaded.</param>
/// <param name="Dtype">Target ONNX precision being downloaded.</param>
/// <param name="File">File name currently being processed.</param>
/// <param name="FileIndex">1-based index of the current file within the variant.</param>
/// <param name="FileCount">Total number of files in the variant.</param>
/// <param name="DownloadedBytes">Bytes downloaded for the current file so far.</param>
/// <param name="TotalBytes">Total expected size in bytes for the current file (<c>0</c> if unknown).</param>
/// <param name="Percent">Download percentage (<c>0</c>–<c>100</c>) for the current file.</param>
/// <param name="Skipped"><c>true</c> if the file was skipped because it already existed with matching size.</param>
internal sealed record DownloadProgressEventDto(
    string Model,
    string Dtype,
    string File,
    int FileIndex,
    int FileCount,
    long DownloadedBytes,
    long TotalBytes,
    int Percent,
    bool Skipped = false);

/// <summary>
/// Result payload returned when <c>download_model</c> completes successfully.
/// </summary>
/// <param name="Model">Model preset that was downloaded.</param>
/// <param name="Dtype">ONNX precision that was downloaded.</param>
/// <param name="Directory">Absolute directory path where the model files are stored.</param>
/// <param name="DownloadedFiles">Number of files downloaded from Hugging Face.</param>
/// <param name="SkippedFiles">Number of files skipped because they already existed locally.</param>
internal sealed record DownloadModelResultDto(
    string Model,
    string Dtype,
    string Directory,
    int DownloadedFiles,
    int SkippedFiles);

/// <summary>
/// Exception thrown when a sidecar RPC request fails or the sidecar process terminates unexpectedly.
/// </summary>
internal sealed class SidecarException(string code, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    /// <summary>
    /// Gets the machine-readable error code reported by the sidecar or transport.
    /// </summary>
    public string Code { get; } = code;
}
