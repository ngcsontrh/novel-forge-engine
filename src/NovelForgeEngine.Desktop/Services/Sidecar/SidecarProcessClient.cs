using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NovelForgeEngine.Desktop.Services.Dictionary;

namespace NovelForgeEngine.Desktop.Services.Sidecar;

/// <summary>
/// Manages a single long-lived <c>NovelForgeEngine.Cli</c> child process over UTF-8 JSON Lines stdio.
/// </summary>
internal sealed partial class SidecarProcessClient : ISidecarClient
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly TimeSpan ShutdownGracePeriod = TimeSpan.FromSeconds(5);

    private readonly ILogger<SidecarProcessClient> logger;
    private readonly Func<(string? ExecutablePath, IReadOnlyList<string> Arguments, string? WorkingDirectory)> _launchResolver;
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<SidecarResponse>> _pending = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Action<SidecarEvent>> _eventHandlers = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of <see cref="SidecarProcessClient"/> using <see cref="SidecarBinaryLocator"/>.
    /// </summary>
    /// <param name="logger">Logger instance for sidecar lifecycle and diagnostics.</param>
    [ActivatorUtilitiesConstructor]
    public SidecarProcessClient(ILogger<SidecarProcessClient> logger)
        : this(logger, static () =>
        {
            var (exe, workDir) = SidecarBinaryLocator.Resolve();
            string modelsDir = Path.Combine(AppContext.BaseDirectory, "models");
            Directory.CreateDirectory(modelsDir);
            string dictDir = DictionaryFileExporter.GetDefaultDictionaryDirectory();
            return (exe, ["--models-dir", modelsDir, "--dictionary-dir", dictDir], workDir);
        })
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="SidecarProcessClient"/> with a custom launch resolver (for testing).
    /// </summary>
    /// <param name="logger">Logger instance for sidecar lifecycle and diagnostics.</param>
    /// <param name="launchResolver">Delegate resolving executable path, arguments, and working directory.</param>
    internal SidecarProcessClient(
        ILogger<SidecarProcessClient> logger,
        Func<(string? ExecutablePath, IReadOnlyList<string> Arguments, string? WorkingDirectory)> launchResolver)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(launchResolver);
        this.logger = logger;
        _launchResolver = launchResolver;
    }

    private Process? _process;
    private Task? _stdoutTask;
    private Task? _stderrTask;
    private CancellationTokenSource? _readerCts;
    private long _nextRequestId;
    private bool _disposed;

    /// <inheritdoc />
    public bool IsRunning => _process is { HasExited: false };

    /// <inheritdoc />
    public string? ExecutablePath { get; private set; }

    /// <inheritdoc />
    public event EventHandler<SidecarEvent>? EventReceived;

    /// <inheritdoc />
    public Task<HealthResultDto> GetHealthAsync(CancellationToken cancellationToken = default) =>
        SendAsync(
            "health",
            paramsElement: null,
            DesktopJsonSerializerContext.Default.HealthResultDto,
            onEvent: null,
            cancellationToken);

    /// <inheritdoc />
    public Task<ModelsResultDto> GetModelsAsync(CancellationToken cancellationToken = default) =>
        SendAsync(
            "models",
            paramsElement: null,
            DesktopJsonSerializerContext.Default.ModelsResultDto,
            onEvent: null,
            cancellationToken);

    /// <inheritdoc />
    public Task<DictionaryStatusResultDto> GetDictionaryStatusAsync(CancellationToken cancellationToken = default) =>
        SendAsync(
            "dictionary",
            paramsElement: null,
            DesktopJsonSerializerContext.Default.DictionaryStatusResultDto,
            onEvent: null,
            cancellationToken);

    /// <inheritdoc />
    public Task<TranslateResultDto> TranslateAsync(
        TranslateParamsDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var paramsElement = JsonSerializer.SerializeToElement(
            request,
            DesktopJsonSerializerContext.Default.TranslateParamsDto);
        return SendAsync(
            "translate",
            paramsElement,
            DesktopJsonSerializerContext.Default.TranslateResultDto,
            onEvent: null,
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<BatchTranslateResultDto> TranslateBatchAsync(
        BatchTranslateParamsDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var paramsElement = JsonSerializer.SerializeToElement(
            request,
            DesktopJsonSerializerContext.Default.BatchTranslateParamsDto);
        return SendAsync(
            "translate_batch",
            paramsElement,
            DesktopJsonSerializerContext.Default.BatchTranslateResultDto,
            onEvent: null,
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<DownloadModelResultDto> DownloadModelAsync(
        DownloadModelParamsDto request,
        IProgress<DownloadProgressEventDto>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var paramsElement = JsonSerializer.SerializeToElement(
            request,
            DesktopJsonSerializerContext.Default.DownloadModelParamsDto);

        Action<SidecarEvent>? onEvent = progress is null
            ? null
            : ev =>
            {
                if (!string.Equals(ev.Event, "download_progress", StringComparison.Ordinal))
                    return;

                var payload = JsonSerializer.Deserialize(
                    ev.Data,
                    DesktopJsonSerializerContext.Default.DownloadProgressEventDto);
                if (payload is not null)
                    progress.Report(payload);
            };

        return SendAsync(
            "download_model",
            paramsElement,
            DesktopJsonSerializerContext.Default.DownloadModelResultDto,
            onEvent,
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task ShutdownAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await StopProcessCoreAsync().ConfigureAwait(false);
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;
        await _lifecycleLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await StopProcessCoreAsync().ConfigureAwait(false);
        }
        finally
        {
            _lifecycleLock.Release();
            _lifecycleLock.Dispose();
            _writeLock.Dispose();
        }
    }

    private async Task<TResult> SendAsync<TResult>(
        string method,
        JsonElement? paramsElement,
        JsonTypeInfo<TResult> resultTypeInfo,
        Action<SidecarEvent>? onEvent,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await EnsureStartedAsync(cancellationToken).ConfigureAwait(false);

        string id = Interlocked.Increment(ref _nextRequestId).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var tcs = new TaskCompletionSource<SidecarResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = tcs;
        if (onEvent is not null)
            _eventHandlers[id] = onEvent;

        bool requestSent = false;
        try
        {
            await WriteLineAsync(new SidecarRequest(id, method, paramsElement), cancellationToken).ConfigureAwait(false);
            requestSent = true;
            var response = await tcs.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

            if (!response.Ok)
            {
                var err = response.Error ?? new SidecarError("unknown_error", "Sidecar returned an error without details.");
                throw new SidecarException(err.Code, err.Message);
            }

            if (response.Result is not { } resultElement)
                throw new SidecarException("empty_result", $"Method '{method}' returned no result payload.");

            return JsonSerializer.Deserialize(resultElement, resultTypeInfo)
                ?? throw new SidecarException("invalid_result", $"Failed to deserialize result for method '{method}'.");
        }
        catch (OperationCanceledException) when (requestSent && cancellationToken.IsCancellationRequested)
        {
            await TrySendCancelAsync(id).ConfigureAwait(false);
            throw;
        }
        finally
        {
            _pending.TryRemove(id, out _);
            _eventHandlers.TryRemove(id, out _);
        }
    }

    private async Task EnsureStartedAsync(CancellationToken cancellationToken)
    {
        if (IsRunning)
            return;

        await _lifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (IsRunning)
                return;

            ObjectDisposedException.ThrowIf(_disposed, this);

            var (executablePath, arguments, workingDirectory) = _launchResolver();
            if (executablePath is null)
            {
                throw new SidecarException(
                    "binary_not_found",
                    "Could not locate NovelForgeEngine.Cli. Build src/NovelForgeEngine.Cli or place it beside the desktop executable.");
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = executablePath,
                WorkingDirectory = workingDirectory ?? Path.GetDirectoryName(executablePath) ?? Environment.CurrentDirectory,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = Utf8NoBom,
                StandardOutputEncoding = Utf8NoBom,
                StandardErrorEncoding = Utf8NoBom,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (string arg in arguments)
                startInfo.ArgumentList.Add(arg);

            var process = new Process
            {
                StartInfo = startInfo,
                EnableRaisingEvents = true,
            };

            if (!process.Start())
            {
                process.Dispose();
                throw new SidecarException("start_failed", $"Failed to start sidecar executable '{executablePath}'.");
            }

            ExecutablePath = executablePath;
            _process = process;
            _readerCts = new CancellationTokenSource();
            var ct = _readerCts.Token;

            _stdoutTask = ReadStdoutLoopAsync(process, ct);
            _stderrTask = ReadStderrLoopAsync(process, ct);

            LogSidecarStarted(executablePath, process.Id);
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    private async Task WriteLineAsync(SidecarRequest request, CancellationToken cancellationToken)
    {
        var process = _process ?? throw new SidecarException("not_running", "Sidecar process is not running.");
        string json = JsonSerializer.Serialize(request, DesktopJsonSerializerContext.Default.SidecarRequest);

        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await process.StandardInput.WriteLineAsync(json.AsMemory(), cancellationToken).ConfigureAwait(false);
            await process.StandardInput.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException ex)
        {
            throw new SidecarException("pipe_closed", "Sidecar stdin pipe closed unexpectedly.", ex);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private async Task TrySendCancelAsync(string targetId)
    {
        if (!IsRunning)
            return;

        try
        {
            string cancelId = Interlocked.Increment(ref _nextRequestId).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var paramsElement = JsonSerializer.SerializeToElement(
                new CancelParamsDto(targetId),
                DesktopJsonSerializerContext.Default.CancelParamsDto);
            await WriteLineAsync(new SidecarRequest(cancelId, "cancel", paramsElement), CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LogCancelSendFailed(ex, targetId);
        }
    }

    private async Task ReadStdoutLoopAsync(Process process, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                string? line = await process.StandardOutput.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                if (line is null)
                    break;

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                HandleStdoutLine(line);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected during shutdown.
        }
        catch (Exception ex)
        {
            LogStdoutReadFailed(ex);
        }
        finally
        {
            FailAllPending(new SidecarException("process_exited", "Sidecar process exited before completing pending requests."));
        }
    }

    private void HandleStdoutLine(string line)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;

            if (root.TryGetProperty("event", out _))
            {
                var sidecarEvent = JsonSerializer.Deserialize(root, DesktopJsonSerializerContext.Default.SidecarEvent);
                if (sidecarEvent is not null)
                {
                    if (sidecarEvent.Id is { } eventId && _eventHandlers.TryGetValue(eventId, out var handler))
                        handler(sidecarEvent);

                    EventReceived?.Invoke(this, sidecarEvent);
                }
                return;
            }

            var response = JsonSerializer.Deserialize(root, DesktopJsonSerializerContext.Default.SidecarResponse);
            if (response?.Id is { } id && _pending.TryRemove(id, out var tcs))
            {
                tcs.TrySetResult(response);
            }
        }
        catch (JsonException ex)
        {
            LogInvalidStdoutJson(ex, line);
        }
    }

    private async Task ReadStderrLoopAsync(Process process, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                string? line = await process.StandardError.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                if (line is null)
                    break;

                if (!string.IsNullOrWhiteSpace(line))
                    LogSidecarStderr(line);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected during shutdown.
        }
        catch (Exception ex)
        {
            LogStderrReadFailed(ex);
        }
    }

    private async Task StopProcessCoreAsync()
    {
        var process = _process;
        if (process is null)
            return;

        _process = null;

        try
        {
            if (!process.HasExited)
            {
                string shutdownId = Interlocked.Increment(ref _nextRequestId).ToString(System.Globalization.CultureInfo.InvariantCulture);
                try
                {
                    string json = JsonSerializer.Serialize(
                        new SidecarRequest(shutdownId, "shutdown"),
                        DesktopJsonSerializerContext.Default.SidecarRequest);

                    await _writeLock.WaitAsync().ConfigureAwait(false);
                    try
                    {
                        await process.StandardInput.WriteLineAsync(json.AsMemory()).ConfigureAwait(false);
                        await process.StandardInput.FlushAsync().ConfigureAwait(false);
                    }
                    finally
                    {
                        _writeLock.Release();
                    }
                }
                catch (IOException)
                {
                    // Process may already be terminating.
                }

                try
                {
                    using var timeoutCts = new CancellationTokenSource(ShutdownGracePeriod);
                    await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    LogSidecarForcedKill(process.Id);
                    process.Kill(entireProcessTree: true);
                }
            }
        }
        finally
        {
            if (_readerCts is not null)
            {
                await _readerCts.CancelAsync().ConfigureAwait(false);
                _readerCts.Dispose();
                _readerCts = null;
            }

            if (_stdoutTask is not null)
            {
                try { await _stdoutTask.ConfigureAwait(false); } catch { /* ignored on teardown */ }
                _stdoutTask = null;
            }

            if (_stderrTask is not null)
            {
                try { await _stderrTask.ConfigureAwait(false); } catch { /* ignored on teardown */ }
                _stderrTask = null;
            }

            FailAllPending(new SidecarException("shutdown", "Sidecar client has been shut down."));
            process.Dispose();
        }
    }

    private void FailAllPending(Exception exception)
    {
        foreach (var pair in _pending)
        {
            if (_pending.TryRemove(pair.Key, out var tcs))
                tcs.TrySetException(exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Started NovelForgeEngine.Cli sidecar '{ExecutablePath}' (pid={ProcessId}).")]
    private partial void LogSidecarStarted(string executablePath, int processId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to send cancel command for request '{RequestId}'.")]
    private partial void LogCancelSendFailed(Exception ex, string requestId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sidecar stderr: {Line}")]
    private partial void LogSidecarStderr(string line);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to read sidecar stdout.")]
    private partial void LogStdoutReadFailed(Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to read sidecar stderr.")]
    private partial void LogStderrReadFailed(Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ignoring invalid JSON line from sidecar stdout: {Line}")]
    private partial void LogInvalidStdoutJson(Exception ex, string line);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sidecar process (pid={ProcessId}) did not exit within grace period; terminating.")]
    private partial void LogSidecarForcedKill(int processId);
}
