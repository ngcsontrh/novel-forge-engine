using Microsoft.Extensions.Logging;
using NovelForgeEngine.AI;

namespace NovelForgeEngine.Cli.Services;

/// <summary>
/// Preloads the default ONNX model in the background at startup without blocking stdio readiness.
/// </summary>
internal sealed partial class ModelPreloadRunner(
    ITranslatorManager manager,
    ILogger<ModelPreloadRunner> logger)
{
    /// <summary>
    /// Starts preloading the default model on a background thread.
    /// </summary>
    /// <param name="cancellationToken">Token signalled when the sidecar shuts down.</param>
    /// <returns>A task representing the background preload operation.</returns>
    public Task StartAsync(CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            try
            {
                if (cancellationToken.IsCancellationRequested)
                    return;

                string defaultId = manager.DefaultModelId;
                var status = manager.GetModels().FirstOrDefault(m => string.Equals(m.Id, defaultId, StringComparison.Ordinal));
                if (status is null || !status.Available)
                {
                    LogModelNotFound(defaultId);
                    return;
                }

                LogPreloadingModel(defaultId);
                manager.Preload(defaultId);
                LogModelPreloaded(defaultId);
            }
            catch (Exception ex)
            {
                LogPreloadFailed(ex);
            }
        }, cancellationToken);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Default model '{ModelId}' directory not found; skipping preload.")]
    private partial void LogModelNotFound(string modelId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Preloading default model '{ModelId}'...")]
    private partial void LogPreloadingModel(string modelId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Default model '{ModelId}' preloaded and ready.")]
    private partial void LogModelPreloaded(string modelId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to preload default translation model.")]
    private partial void LogPreloadFailed(Exception ex);
}
