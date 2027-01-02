using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using NovelForgeEngine.Cli.Configuration;
using NovelForgeEngine.Cli.Dtos;
using NovelForgeEngine.Cli.Services;

namespace NovelForgeEngine.Cli.Tests;

/// <summary>
/// Unit tests for <see cref="ModelDownloadService"/>.
/// </summary>
public sealed class ModelDownloadServiceTests : IDisposable
{
    private static readonly string[] AllFiles =
    [
        "encoder_model.onnx",
        "decoder_model.onnx",
        "decoder_with_past_model.onnx",
        "config.json",
        "vocab.json",
        "source.spm",
        "target.spm",
    ];

    private readonly string _tempRoot;

    public ModelDownloadServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"novelforge-dl-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
                Directory.Delete(_tempRoot, recursive: true);
        }
        catch (IOException)
        {
            // Ignore transient cleanup errors on temp directories.
        }
    }

    [Fact]
    public async Task DownloadAsync_FullVariant_DownloadsThenSkipsThenForceRedownloads()
    {
        var fileBytes = Encoding.UTF8.GetBytes("test-content-12345");
        string treeJson = BuildTreeJson("fp32", AllFiles, fileBytes.Length);
        int fileRequestCount = 0;
        string? seenAuthHeader = null;

        using var handler = new FakeHttpMessageHandler((req, _) =>
        {
            seenAuthHeader ??= req.Headers.Authorization?.ToString();
            string path = req.RequestUri!.AbsolutePath;
            if (path.Contains("/api/models/", StringComparison.Ordinal))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(treeJson, Encoding.UTF8, "application/json"),
                });
            }

            Interlocked.Increment(ref fileRequestCount);
            var content = new ByteArrayContent(fileBytes);
            content.Headers.ContentLength = fileBytes.Length;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });

        using var httpClient = new HttpClient(handler);
        var service = new ModelDownloadService(
            httpClient,
            new ModelStorageOptions(_tempRoot),
            NullLogger<ModelDownloadService>.Instance);

        var firstProgress = new List<DownloadProgressEventDto>();
        var firstResult = await service.DownloadAsync(
            "hachimi60",
            "fp32",
            "main",
            "hf_test_token",
            force: false,
            firstProgress.Add,
            TestContext.Current.CancellationToken);

        Assert.Equal("Bearer hf_test_token", seenAuthHeader);
        Assert.Equal(7, firstResult.DownloadedFiles);
        Assert.Equal(0, firstResult.SkippedFiles);
        Assert.Equal(7, fileRequestCount);
        Assert.Equal(7, firstProgress.Count(static p => p.Percent == 100 && !p.Skipped));
        Assert.All(AllFiles, f => Assert.True(File.Exists(Path.Combine(firstResult.Directory, f))));

        var skipProgress = new List<DownloadProgressEventDto>();
        var skipResult = await service.DownloadAsync(
            "hachimi60",
            "fp32",
            "main",
            hfToken: null,
            force: false,
            skipProgress.Add,
            TestContext.Current.CancellationToken);

        Assert.Equal(0, skipResult.DownloadedFiles);
        Assert.Equal(7, skipResult.SkippedFiles);
        Assert.Equal(7, fileRequestCount);
        Assert.All(skipProgress, static p => Assert.True(p.Skipped));

        var forceResult = await service.DownloadAsync(
            "hachimi60",
            "fp32",
            "main",
            hfToken: null,
            force: true,
            onProgress: null,
            TestContext.Current.CancellationToken);

        Assert.Equal(7, forceResult.DownloadedFiles);
        Assert.Equal(0, forceResult.SkippedFiles);
        Assert.Equal(14, fileRequestCount);
    }

    [Fact]
    public async Task DownloadAsync_CancelledMidStream_DeletesPartFileAndThrows()
    {
        string treeJson = BuildTreeJson("int8", AllFiles, 1024);
        using var cts = new CancellationTokenSource();

        using var handler = new FakeHttpMessageHandler((req, _) =>
        {
            string path = req.RequestUri!.AbsolutePath;
            if (path.Contains("/api/models/", StringComparison.Ordinal))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(treeJson, Encoding.UTF8, "application/json"),
                });
            }

            var content = new StreamContent(new CancellingStream(cts));
            content.Headers.ContentLength = 1024;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });

        using var httpClient = new HttpClient(handler);
        var service = new ModelDownloadService(
            httpClient,
            new ModelStorageOptions(_tempRoot),
            NullLogger<ModelDownloadService>.Instance);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.DownloadAsync(
                "hachimi40",
                "int8",
                "main",
                hfToken: null,
                force: false,
                onProgress: null,
                cts.Token));

        string variantDir = Path.Combine(_tempRoot, "HachimiMT-40-QT-ONNX", "int8");
        Assert.Empty(Directory.GetFiles(variantDir, "*.part"));
        Assert.Empty(Directory.GetFiles(variantDir, "*.onnx"));
    }

    [Fact]
    public async Task DownloadAsync_MissingRequiredFile_ThrowsInvalidOperationException()
    {
        string treeJson = BuildTreeJson("fp32", ["config.json", "vocab.json"], 10);
        using var handler = new FakeHttpMessageHandler((req, _) =>
        {
            string path = req.RequestUri!.AbsolutePath;
            if (path.Contains("/api/models/", StringComparison.Ordinal))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(treeJson, Encoding.UTF8, "application/json"),
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(new byte[10]),
            });
        });

        using var httpClient = new HttpClient(handler);
        var service = new ModelDownloadService(
            httpClient,
            new ModelStorageOptions(_tempRoot),
            NullLogger<ModelDownloadService>.Instance);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DownloadAsync(
                "hachimi60",
                "fp32",
                "main",
                hfToken: null,
                force: false,
                onProgress: null,
                TestContext.Current.CancellationToken));

        Assert.Contains("encoder_model.onnx", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DownloadAsync_NonSuccessTreeResponse_ThrowsHttpRequestException()
    {
        using var handler = new FakeHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));

        using var httpClient = new HttpClient(handler);
        var service = new ModelDownloadService(
            httpClient,
            new ModelStorageOptions(_tempRoot),
            NullLogger<ModelDownloadService>.Instance);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.DownloadAsync(
                "hachimi60",
                "fp32",
                "main",
                hfToken: null,
                force: false,
                onProgress: null,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public void IsSupportedVariant_Hachimi2_OnlyAllowsInt8()
    {
        Assert.True(ModelDownloadService.IsSupportedVariant("hachimi2-30", "int8"));
        Assert.False(ModelDownloadService.IsSupportedVariant("hachimi2-30", "fp32"));
        Assert.False(ModelDownloadService.IsSupportedVariant("hachimi2-30", "fp16"));
    }

    [Fact]
    public async Task DownloadAsync_Hachimi2_FetchesOnnxSubdirAndRootMetadata()
    {
        byte[] payload = [1, 2, 3, 4];
        string onnxTree = BuildTreeJson("onnx/int8", ["encoder.onnx", "decoder.onnx"], payload.Length);
        string rootTree =
            "[{\"type\":\"file\",\"path\":\"config.json\",\"size\":4}," +
            "{\"type\":\"file\",\"path\":\"generation_config.json\",\"size\":4}," +
            "{\"type\":\"file\",\"path\":\"vocab.json\",\"size\":4}," +
            "{\"type\":\"file\",\"path\":\"source.spm\",\"size\":4}," +
            "{\"type\":\"file\",\"path\":\"target.spm\",\"size\":4}," +
            "{\"type\":\"file\",\"path\":\"model.safetensors\",\"size\":999}]";

        var requestedPaths = new List<string>();
        using var handler = new FakeHttpMessageHandler((req, _) =>
        {
            string url = req.RequestUri!.AbsolutePath;
            requestedPaths.Add(url);

            if (url.EndsWith("/tree/main/onnx/int8", StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(onnxTree) });

            if (url.EndsWith("/tree/main", StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(rootTree) });

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) });
        });

        using var httpClient = new HttpClient(handler);
        var service = new ModelDownloadService(
            httpClient,
            new ModelStorageOptions(_tempRoot),
            NullLogger<ModelDownloadService>.Instance);

        var result = await service.DownloadAsync(
            "hachimi2-30",
            "int8",
            "main",
            hfToken: null,
            force: false,
            onProgress: null,
            TestContext.Current.CancellationToken);

        Assert.Equal("hachimi2-30", result.Model);
        Assert.Equal("int8", result.Dtype);
        Assert.Equal(7, result.DownloadedFiles);
        Assert.Equal(0, result.SkippedFiles);
        Assert.True(File.Exists(Path.Combine(result.Directory, "encoder.onnx")));
        Assert.True(File.Exists(Path.Combine(result.Directory, "decoder.onnx")));
        Assert.True(File.Exists(Path.Combine(result.Directory, "config.json")));
        Assert.True(File.Exists(Path.Combine(result.Directory, "vocab.json")));
        Assert.True(File.Exists(Path.Combine(result.Directory, "source.spm")));
        Assert.True(File.Exists(Path.Combine(result.Directory, "target.spm")));
        Assert.False(File.Exists(Path.Combine(result.Directory, "model.safetensors")));
        Assert.DoesNotContain(requestedPaths, p => p.Contains("model.safetensors", StringComparison.Ordinal));
    }

    private static string BuildTreeJson(string dtype, IEnumerable<string> fileNames, long size)
    {
        string items = string.Join(
            ',',
            fileNames.Select(f => $"{{\"type\":\"file\",\"path\":\"{dtype}/{f}\",\"size\":{size}}}"));
        return $"[{items}]";
    }

    private sealed class FakeHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            handler(request, cancellationToken);
    }

    private sealed class CancellingStream(CancellationTokenSource cts) : Stream
    {
        private int _calls;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _calls) == 1)
            {
                buffer.Span[0] = 42;
                return ValueTask.FromResult(1);
            }

            cts.Cancel();
            return ValueTask.FromCanceled<int>(cts.Token);
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
