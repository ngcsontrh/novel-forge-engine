using NovelForgeEngine.Cli.Dtos;

namespace NovelForgeEngine.Cli.Services;

/// <summary>
/// Downloads prebuilt ONNX model variants from Hugging Face into the configured models root directory.
/// </summary>
internal interface IModelDownloadService
{
    /// <summary>
    /// Downloads all files for the specified model preset and precision variant, emitting progress callbacks.
    /// </summary>
    /// <param name="model">Model preset identifier (e.g. <c>hachimi60</c> or <c>hachimi40</c>).</param>
    /// <param name="dtype">ONNX precision subfolder (<c>fp32</c> or <c>int8</c>).</param>
    /// <param name="revision">Hugging Face branch, tag, or commit hash.</param>
    /// <param name="hfToken">Optional Hugging Face bearer token.</param>
    /// <param name="force">Whether to re-download files even if they already exist with matching size.</param>
    /// <param name="onProgress">Optional callback invoked on skip, periodic download updates, and file completion.</param>
    /// <param name="cancellationToken">Token signalled to abort the download and remove partial temp files.</param>
    /// <returns>Summary of the completed download operation.</returns>
    Task<DownloadModelResultDto> DownloadAsync(
        string model,
        string dtype,
        string revision,
        string? hfToken,
        bool force,
        Action<DownloadProgressEventDto>? onProgress,
        CancellationToken cancellationToken);
}
