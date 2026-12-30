namespace NovelForgeEngine.Desktop.Services.Sidecar;

/// <summary>
/// Client interface for communicating with the <c>NovelForgeEngine.Cli</c> stdio sidecar process.
/// </summary>
internal interface ISidecarClient : IAsyncDisposable
{
    /// <summary>
    /// Gets a value indicating whether the sidecar child process is currently running.
    /// </summary>
    bool IsRunning { get; }

    /// <summary>
    /// Gets the resolved path of the sidecar executable once started, if found.
    /// </summary>
    string? ExecutablePath { get; }

    /// <summary>
    /// Raised when the sidecar emits a streaming event (e.g. <c>download_progress</c>).
    /// </summary>
    event EventHandler<SidecarEvent>? EventReceived;

    /// <summary>
    /// Queries the sidecar's <c>health</c> status and loaded models.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token for the request.</param>
    /// <returns>Health status reported by the sidecar.</returns>
    Task<HealthResultDto> GetHealthAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists translation models detected by the sidecar.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token for the request.</param>
    /// <returns>Available models payload.</returns>
    Task<ModelsResultDto> GetModelsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Queries the external dictionary status from the sidecar.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token for the request.</param>
    /// <returns>Dictionary status payload.</returns>
    Task<DictionaryStatusResultDto> GetDictionaryStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Translates a single chapter or text block via the <c>translate</c> method.
    /// </summary>
    /// <param name="request">Translation parameters.</param>
    /// <param name="cancellationToken">Cancellation token for the request.</param>
    /// <returns>Translated text and metadata.</returns>
    Task<TranslateResultDto> TranslateAsync(
        TranslateParamsDto request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Translates a batch of chapters (up to 10) via the <c>translate_batch</c> method.
    /// </summary>
    /// <param name="request">Batch translation parameters.</param>
    /// <param name="cancellationToken">Cancellation token for the request.</param>
    /// <returns>Translated chapter results and metadata.</returns>
    Task<BatchTranslateResultDto> TranslateBatchAsync(
        BatchTranslateParamsDto request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads a model variant from Hugging Face via the <c>download_model</c> method.
    /// </summary>
    /// <param name="request">Download parameters.</param>
    /// <param name="progress">Optional progress callback receiving <c>download_progress</c> events for this request.</param>
    /// <param name="cancellationToken">Cancellation token for the request.</param>
    /// <returns>Download completion summary.</returns>
    Task<DownloadModelResultDto> DownloadModelAsync(
        DownloadModelParamsDto request,
        IProgress<DownloadProgressEventDto>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gracefully shuts down the sidecar process if running.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token for the shutdown handshake.</param>
    Task ShutdownAsync(CancellationToken cancellationToken = default);
}
