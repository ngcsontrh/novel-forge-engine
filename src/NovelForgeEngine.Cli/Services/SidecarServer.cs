using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using NovelForgeEngine.Cli.Dtos;

namespace NovelForgeEngine.Cli.Services;

/// <summary>
/// Multiplexed JSON Lines stdio server supporting concurrent requests, per-request cancellation,
/// and graceful shutdown.
/// </summary>
internal sealed partial class SidecarServer(
    ISidecarDispatcher dispatcher,
    ILogger<SidecarServer> logger)
{
    private static readonly TimeSpan ShutdownDrainTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Reads JSON Lines requests from <paramref name="input"/> and writes serialized responses
    /// to <paramref name="output"/> until <c>shutdown</c>, EOF, or <paramref name="cancellationToken"/> fires.
    /// </summary>
    /// <param name="input">Reader for incoming UTF-8 JSON Lines requests.</param>
    /// <param name="output">Writer for outgoing UTF-8 JSON Lines responses.</param>
    /// <param name="cancellationToken">External cancellation token (e.g. Ctrl+C).</param>
    public async Task RunAsync(TextReader input, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);

        var outgoing = Channel.CreateUnbounded<string>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
        });

        var writerTask = WriteLoopAsync(output, outgoing.Reader);
        var activeRequests = new ConcurrentDictionary<string, CancellationTokenSource>(StringComparer.Ordinal);
        var inFlightTasks = new ConcurrentDictionary<long, Task>();
        long nextTaskKey = 0;

        using var loopCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        bool drainedGracefully = false;

        try
        {
            while (!loopCts.IsCancellationRequested)
            {
                string? line;
                try
                {
                    line = await input.ReadLineAsync(loopCts.Token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                if (line is null)
                {
                    drainedGracefully = true;
                    break;
                }

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                SidecarRequest? request;
                try
                {
                    request = JsonSerializer.Deserialize(line, CliJsonSerializerContext.Default.SidecarRequest);
                }
                catch (JsonException ex)
                {
                    EnqueueResponse(outgoing.Writer, new SidecarResponse(
                        Id: null,
                        Ok: false,
                        Error: new SidecarError("invalid_json", $"Failed to parse request JSON: {ex.Message}")));
                    continue;
                }

                if (request is null || string.IsNullOrWhiteSpace(request.Method))
                {
                    EnqueueResponse(outgoing.Writer, new SidecarResponse(
                        Id: request?.Id,
                        Ok: false,
                        Error: new SidecarError("invalid_request", "Request must specify a non-empty 'method'.")));
                    continue;
                }

                if (string.Equals(request.Method, "cancel", StringComparison.OrdinalIgnoreCase))
                {
                    HandleCancel(request, activeRequests, outgoing.Writer);
                    continue;
                }

                if (string.Equals(request.Method, "shutdown", StringComparison.OrdinalIgnoreCase))
                {
                    var result = JsonSerializer.SerializeToElement(
                        new ShutdownResultDto(Stopping: true),
                        CliJsonSerializerContext.Default.ShutdownResultDto);
                    EnqueueResponse(outgoing.Writer, new SidecarResponse(request.Id, Ok: true, Result: result));
                    await loopCts.CancelAsync();
                    break;
                }

                long taskKey = Interlocked.Increment(ref nextTaskKey);
                var reqCts = CancellationTokenSource.CreateLinkedTokenSource(loopCts.Token);
                string? registeredId = !string.IsNullOrWhiteSpace(request.Id) ? request.Id : null;
                if (registeredId is not null)
                    activeRequests[registeredId] = reqCts;

                var task = ExecuteRequestAsync(
                    request,
                    registeredId,
                    reqCts,
                    activeRequests,
                    outgoing.Writer,
                    inFlightTasks,
                    taskKey);

                inFlightTasks[taskKey] = task;
            }
        }
        finally
        {
            await DrainInFlightTasksAsync(inFlightTasks, drainedGracefully);
            outgoing.Writer.TryComplete();
            await writerTask;
        }
    }

    private static void HandleCancel(
        SidecarRequest request,
        ConcurrentDictionary<string, CancellationTokenSource> activeRequests,
        ChannelWriter<string> writer)
    {
        if (request.Params is not { ValueKind: JsonValueKind.Object } paramsElement)
        {
            EnqueueResponse(writer, new SidecarResponse(
                request.Id,
                Ok: false,
                Error: new SidecarError("validation_error", "Params object with 'targetId' is required for 'cancel'.")));
            return;
        }

        CancelParamsDto? payload;
        try
        {
            payload = JsonSerializer.Deserialize(paramsElement, CliJsonSerializerContext.Default.CancelParamsDto);
        }
        catch (JsonException ex)
        {
            EnqueueResponse(writer, new SidecarResponse(
                request.Id,
                Ok: false,
                Error: new SidecarError("invalid_params", $"Invalid 'cancel' params: {ex.Message}")));
            return;
        }

        if (payload is null || string.IsNullOrWhiteSpace(payload.TargetId))
        {
            EnqueueResponse(writer, new SidecarResponse(
                request.Id,
                Ok: false,
                Error: new SidecarError("validation_error", "'targetId' must not be empty.")));
            return;
        }

        bool cancelled = false;
        if (activeRequests.TryGetValue(payload.TargetId, out var targetCts))
        {
            try
            {
                targetCts.Cancel();
                cancelled = true;
            }
            catch (ObjectDisposedException)
            {
                cancelled = false;
            }
        }

        var result = JsonSerializer.SerializeToElement(
            new CancelResultDto(payload.TargetId, cancelled),
            CliJsonSerializerContext.Default.CancelResultDto);
        EnqueueResponse(writer, new SidecarResponse(request.Id, Ok: true, Result: result));
    }

    private async Task ExecuteRequestAsync(
        SidecarRequest request,
        string? registeredId,
        CancellationTokenSource reqCts,
        ConcurrentDictionary<string, CancellationTokenSource> activeRequests,
        ChannelWriter<string> writer,
        ConcurrentDictionary<long, Task> inFlightTasks,
        long taskKey)
    {
        try
        {
            var response = await dispatcher.DispatchAsync(
                request,
                ev => EnqueueEvent(writer, ev),
                reqCts.Token);
            EnqueueResponse(writer, response);
        }
        catch (OperationCanceledException)
        {
            EnqueueResponse(writer, new SidecarResponse(
                request.Id,
                Ok: false,
                Error: new SidecarError("cancelled", "Request was cancelled.")));
        }
        catch (Exception ex)
        {
            LogRequestFailed(ex, request.Method, request.Id);
            EnqueueResponse(writer, new SidecarResponse(
                request.Id,
                Ok: false,
                Error: new SidecarError("internal_error", "An unexpected internal error occurred.")));
        }
        finally
        {
            if (registeredId is not null)
                activeRequests.TryRemove(new KeyValuePair<string, CancellationTokenSource>(registeredId, reqCts));

            reqCts.Dispose();
            inFlightTasks.TryRemove(taskKey, out _);
        }
    }

    private static async Task DrainInFlightTasksAsync(ConcurrentDictionary<long, Task> inFlightTasks, bool waitIndefinitely)
    {
        if (inFlightTasks.IsEmpty)
            return;

        var pending = inFlightTasks.Values.ToArray();
        if (waitIndefinitely)
        {
            await Task.WhenAll(pending);
            return;
        }

        try
        {
            await Task.WhenAll(pending).WaitAsync(ShutdownDrainTimeout);
        }
        catch (TimeoutException)
        {
            // Exit promptly if a task does not observe cancellation before timeout.
        }
        catch (OperationCanceledException)
        {
            // Expected during forced shutdown.
        }
    }

    private static void EnqueueResponse(ChannelWriter<string> writer, SidecarResponse response)
    {
        string json = JsonSerializer.Serialize(response, CliJsonSerializerContext.Default.SidecarResponse);
        writer.TryWrite(json);
    }

    private static void EnqueueEvent(ChannelWriter<string> writer, SidecarEvent sidecarEvent)
    {
        string json = JsonSerializer.Serialize(sidecarEvent, CliJsonSerializerContext.Default.SidecarEvent);
        writer.TryWrite(json);
    }

    private static async Task WriteLoopAsync(TextWriter output, ChannelReader<string> reader)
    {
        await foreach (string line in reader.ReadAllAsync(CancellationToken.None))
        {
            await output.WriteLineAsync(line.AsMemory());
            await output.FlushAsync();
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception while processing method '{Method}' (id='{RequestId}').")]
    private partial void LogRequestFailed(Exception ex, string method, string? requestId);
}
