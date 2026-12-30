using NovelForgeEngine.Cli.Dtos;

namespace NovelForgeEngine.Cli.Services;

/// <summary>
/// Dispatches non-control JSON Lines sidecar requests to the underlying AI services.
/// </summary>
internal interface ISidecarDispatcher
{
    /// <summary>
    /// Executes a single sidecar request and returns the corresponding protocol response.
    /// </summary>
    /// <param name="request">Incoming request envelope.</param>
    /// <param name="emitEvent">Callback for emitting streaming server-to-client events before the final response.</param>
    /// <param name="cancellationToken">Token signalled if the caller cancels the request or shuts down.</param>
    /// <returns>The response envelope echoing <see cref="SidecarRequest.Id"/>.</returns>
    Task<SidecarResponse> DispatchAsync(
        SidecarRequest request,
        Action<SidecarEvent> emitEvent,
        CancellationToken cancellationToken);
}
