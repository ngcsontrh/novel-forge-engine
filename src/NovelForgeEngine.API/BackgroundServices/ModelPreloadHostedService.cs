using NovelForgeEngine.AI;

namespace NovelForgeEngine.API.BackgroundServices;

/// <summary>
/// Preloads the default ONNX model in the background after startup so <c>/api/health</c>
/// responds immediately without blocking container readiness.
/// </summary>
internal sealed partial class ModelPreloadHostedService(
    ITranslatorManager manager,
    ILogger<ModelPreloadHostedService> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        return Task.Run(() =>
        {
            try
            {
                var defaultId = manager.DefaultModelId;
                var status = manager.GetModels().FirstOrDefault(m => m.Id == defaultId);
                if (status is null || !status.Available)
                {
                    LogModelNotFound(defaultId);
                    return;
                }

                LogPreloadingModel(defaultId);
                manager.Preload(defaultId);
                string activeProvider = manager.GetModels()
                    .FirstOrDefault(m => m.Id == defaultId)?.ExecutionProvider ?? "unknown";
                LogModelPreloaded(defaultId, activeProvider);
            }
            catch (Exception ex)
            {
                LogPreloadFailed(ex);
            }
        }, stoppingToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Default model '{ModelId}' directory not found; skipping preload.")]
    private partial void LogModelNotFound(string modelId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Preloading default model '{ModelId}'...")]
    private partial void LogPreloadingModel(string modelId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Default model '{ModelId}' preloaded and ready on '{Provider}'.")]
    private partial void LogModelPreloaded(string modelId, string provider);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to preload default translation model.")]
    private partial void LogPreloadFailed(Exception ex);
}
