using System.Text.Json;

namespace NovelForgeEngine.Cli.Dtos;

/// <summary>
/// Envelope for an incoming JSON Lines sidecar request on <c>stdin</c>.
/// </summary>
/// <param name="Id">Optional caller-assigned identifier echoed back in the response for multiplexing.</param>
/// <param name="Method">Sidecar command method name (e.g. <c>health</c>, <c>translate</c>, <c>cancel</c>).</param>
/// <param name="Params">Optional JSON payload containing method parameters.</param>
internal sealed record SidecarRequest(
    string? Id,
    string Method,
    JsonElement? Params = null);

/// <summary>
/// Envelope for an outgoing JSON Lines sidecar response on <c>stdout</c>.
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
/// Envelope for a streaming server-to-client event emitted on <c>stdout</c> while a request is running.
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
/// Result returned for the <c>cancel</c> control command.
/// </summary>
/// <param name="TargetId">Identifier of the request targeted for cancellation.</param>
/// <param name="Cancelled"><c>true</c> if an active request with <paramref name="TargetId"/> was found and signalled.</param>
internal sealed record CancelResultDto(string TargetId, bool Cancelled);

/// <summary>
/// Result returned for the <c>shutdown</c> control command.
/// </summary>
/// <param name="Stopping"><c>true</c> when the sidecar has begun shutting down.</param>
internal sealed record ShutdownResultDto(bool Stopping);
