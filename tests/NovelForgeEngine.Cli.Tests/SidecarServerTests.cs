using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Logging.Abstractions;
using NovelForgeEngine.Cli.Dtos;
using NovelForgeEngine.Cli.Services;

namespace NovelForgeEngine.Cli.Tests;

/// <summary>
/// Unit tests for <see cref="SidecarServer"/>.
/// </summary>
public sealed class SidecarServerTests
{
    [Fact]
    public async Task RunAsync_InvalidJsonAndMissingMethod_ReturnsStructuredErrors()
    {
        var server = new SidecarServer(new StubDispatcher(), NullLogger<SidecarServer>.Instance);
        using var input = new StringReader("{not-json\n{\"id\":\"m1\"}\n");
        using var output = new StringWriter();

        await server.RunAsync(input, output, TestContext.Current.CancellationToken);

        var responses = ParseResponses(output.ToString());
        Assert.Equal(2, responses.Count);
        Assert.False(responses[0].Ok);
        Assert.Equal("invalid_json", responses[0].Error?.Code);
        Assert.False(responses[1].Ok);
        Assert.Equal("m1", responses[1].Id);
        Assert.Equal("invalid_request", responses[1].Error?.Code);
    }

    [Fact]
    public async Task RunAsync_OmittedId_SucceedsWithoutId()
    {
        var server = new SidecarServer(new StubDispatcher(), NullLogger<SidecarServer>.Instance);
        using var input = new StringReader("{\"method\":\"health\"}\n");
        using var output = new StringWriter();

        await server.RunAsync(input, output, TestContext.Current.CancellationToken);

        var responses = ParseResponses(output.ToString());
        Assert.Single(responses);
        Assert.Null(responses[0].Id);
        Assert.True(responses[0].Ok);
    }

    [Fact]
    public async Task RunAsync_MultiplexedRequests_FastRequestCompletesBeforeSlowRequest()
    {
        var slowStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSlow = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var dispatcher = new CallbackDispatcher(async (req, _, ct) =>
        {
            if (req.Method == "slow")
            {
                slowStarted.TrySetResult();
                await releaseSlow.Task.WaitAsync(ct);
                return new SidecarResponse(req.Id, Ok: true);
            }

            return new SidecarResponse(req.Id, Ok: true);
        });

        var server = new SidecarServer(dispatcher, NullLogger<SidecarServer>.Instance);
        var inChannel = Channel.CreateUnbounded<string>();
        var outChannel = Channel.CreateUnbounded<string>();

        using var reader = new ChannelTextReader(inChannel.Reader);
        using var writer = new ChannelTextWriter(outChannel.Writer);

        var serverTask = server.RunAsync(reader, writer, TestContext.Current.CancellationToken);

        inChannel.Writer.TryWrite("{\"id\":\"slow-1\",\"method\":\"slow\"}");
        await slowStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        inChannel.Writer.TryWrite("{\"id\":\"fast-2\",\"method\":\"health\"}");
        string firstLine = await outChannel.Reader.ReadAsync(TestContext.Current.CancellationToken)
            .AsTask()
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var firstResponse = JsonSerializer.Deserialize(firstLine, CliJsonSerializerContext.Default.SidecarResponse);
        Assert.NotNull(firstResponse);
        Assert.Equal("fast-2", firstResponse.Id);
        Assert.True(firstResponse.Ok);

        releaseSlow.TrySetResult();
        inChannel.Writer.TryComplete();

        string secondLine = await outChannel.Reader.ReadAsync(TestContext.Current.CancellationToken)
            .AsTask()
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var secondResponse = JsonSerializer.Deserialize(secondLine, CliJsonSerializerContext.Default.SidecarResponse);
        Assert.NotNull(secondResponse);
        Assert.Equal("slow-1", secondResponse.Id);
        Assert.True(secondResponse.Ok);

        await serverTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task RunAsync_StreamingEvents_AreWrittenBeforeFinalResponse()
    {
        var dispatcher = new CallbackDispatcher((req, emitEvent, _) =>
        {
            var data = JsonSerializer.SerializeToElement(
                new DownloadProgressEventDto("hachimi60", "fp32", "encoder_model.onnx", 1, 7, 50, 100, 50),
                CliJsonSerializerContext.Default.DownloadProgressEventDto);
            emitEvent(new SidecarEvent(req.Id, "download_progress", data));
            return Task.FromResult(new SidecarResponse(req.Id, Ok: true));
        });

        var server = new SidecarServer(dispatcher, NullLogger<SidecarServer>.Instance);
        using var input = new StringReader("{\"id\":\"dl-1\",\"method\":\"download_model\"}\n");
        using var output = new StringWriter();

        await server.RunAsync(input, output, TestContext.Current.CancellationToken);

        string[] lines = output.ToString()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(2, lines.Length);

        var ev = JsonSerializer.Deserialize(lines[0], CliJsonSerializerContext.Default.SidecarEvent);
        Assert.NotNull(ev);
        Assert.Equal("dl-1", ev.Id);
        Assert.Equal("download_progress", ev.Event);

        var resp = JsonSerializer.Deserialize(lines[1], CliJsonSerializerContext.Default.SidecarResponse);
        Assert.NotNull(resp);
        Assert.Equal("dl-1", resp.Id);
        Assert.True(resp.Ok);
    }

    [Fact]
    public async Task RunAsync_CancelInFlightRequest_CancelsOnlyTargetRequest()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var dispatcher = new CallbackDispatcher(async (req, _, ct) =>
        {
            if (req.Method == "slow")
            {
                started.TrySetResult();
                await Task.Delay(TimeSpan.FromSeconds(30), ct);
            }

            return new SidecarResponse(req.Id, Ok: true);
        });

        var server = new SidecarServer(dispatcher, NullLogger<SidecarServer>.Instance);
        var inChannel = Channel.CreateUnbounded<string>();
        var outChannel = Channel.CreateUnbounded<string>();

        using var reader = new ChannelTextReader(inChannel.Reader);
        using var writer = new ChannelTextWriter(outChannel.Writer);

        var serverTask = server.RunAsync(reader, writer, TestContext.Current.CancellationToken);

        inChannel.Writer.TryWrite("{\"id\":\"job-1\",\"method\":\"slow\"}");
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        inChannel.Writer.TryWrite("{\"id\":\"ctl-1\",\"method\":\"cancel\",\"params\":{\"targetId\":\"job-1\"}}");
        inChannel.Writer.TryComplete();

        await serverTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var responses = DrainResponses(outChannel.Reader);
        var cancelResp = responses.Single(static r => r.Id == "ctl-1");
        Assert.True(cancelResp.Ok);
        var cancelResult = JsonSerializer.Deserialize(cancelResp.Result!.Value, CliJsonSerializerContext.Default.CancelResultDto);
        Assert.NotNull(cancelResult);
        Assert.True(cancelResult.Cancelled);

        var jobResp = responses.Single(static r => r.Id == "job-1");
        Assert.False(jobResp.Ok);
        Assert.Equal("cancelled", jobResp.Error?.Code);
    }

    [Fact]
    public async Task RunAsync_Shutdown_StopsImmediatelyAndReturnsStoppingTrue()
    {
        var server = new SidecarServer(new StubDispatcher(), NullLogger<SidecarServer>.Instance);
        using var input = new StringReader("{\"id\":\"s1\",\"method\":\"shutdown\"}\n{\"id\":\"after\",\"method\":\"health\"}\n");
        using var output = new StringWriter();

        await server.RunAsync(input, output, TestContext.Current.CancellationToken);

        var responses = ParseResponses(output.ToString());
        Assert.Single(responses);
        Assert.Equal("s1", responses[0].Id);
        Assert.True(responses[0].Ok);

        var result = JsonSerializer.Deserialize(responses[0].Result!.Value, CliJsonSerializerContext.Default.ShutdownResultDto);
        Assert.NotNull(result);
        Assert.True(result.Stopping);
    }

    [Fact]
    public async Task RunAsync_Eof_DrainsInFlightTasksBeforeExiting()
    {
        var dispatcher = new CallbackDispatcher(async (req, _, ct) =>
        {
            await Task.Delay(50, ct);
            return new SidecarResponse(req.Id, Ok: true);
        });

        var server = new SidecarServer(dispatcher, NullLogger<SidecarServer>.Instance);
        using var input = new StringReader("{\"id\":\"a\",\"method\":\"health\"}\n{\"id\":\"b\",\"method\":\"models\"}\n");
        using var output = new StringWriter();

        await server.RunAsync(input, output, TestContext.Current.CancellationToken);

        var responses = ParseResponses(output.ToString());
        Assert.Equal(2, responses.Count);
        Assert.Contains(responses, static r => r.Id == "a" && r.Ok);
        Assert.Contains(responses, static r => r.Id == "b" && r.Ok);
    }

    private static List<SidecarResponse> ParseResponses(string output) =>
        output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(static line => JsonSerializer.Deserialize(line, CliJsonSerializerContext.Default.SidecarResponse)!)
            .ToList();

    private static List<SidecarResponse> DrainResponses(ChannelReader<string> reader)
    {
        var list = new List<SidecarResponse>();
        while (reader.TryRead(out string? line))
            list.Add(JsonSerializer.Deserialize(line, CliJsonSerializerContext.Default.SidecarResponse)!);
        return list;
    }

    private sealed class StubDispatcher : ISidecarDispatcher
    {
        public Task<SidecarResponse> DispatchAsync(
            SidecarRequest request,
            Action<SidecarEvent> emitEvent,
            CancellationToken cancellationToken) =>
            Task.FromResult(new SidecarResponse(request.Id, Ok: true));
    }

    private sealed class CallbackDispatcher(
        Func<SidecarRequest, Action<SidecarEvent>, CancellationToken, Task<SidecarResponse>> handler) : ISidecarDispatcher
    {
        public Task<SidecarResponse> DispatchAsync(
            SidecarRequest request,
            Action<SidecarEvent> emitEvent,
            CancellationToken cancellationToken) =>
            handler(request, emitEvent, cancellationToken);
    }

    private sealed class ChannelTextReader(ChannelReader<string> reader) : TextReader
    {
        public override async ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
        {
            while (await reader.WaitToReadAsync(cancellationToken))
            {
                if (reader.TryRead(out string? line))
                    return line;
            }

            return null;
        }
    }

    private sealed class ChannelTextWriter(ChannelWriter<string> writer) : TextWriter
    {
        public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;

        public override Task WriteLineAsync(ReadOnlyMemory<char> buffer, CancellationToken cancellationToken = default)
        {
            writer.TryWrite(buffer.ToString());
            return Task.CompletedTask;
        }

        public override Task FlushAsync() => Task.CompletedTask;
    }
}
