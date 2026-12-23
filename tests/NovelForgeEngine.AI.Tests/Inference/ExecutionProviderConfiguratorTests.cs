namespace NovelForgeEngine.AI.Tests.Inference;

public sealed class ExecutionProviderConfiguratorTests
{
    [Theory]
    [InlineData("auto", ExecutionProviderKind.Auto)]
    [InlineData("AUTO", ExecutionProviderKind.Auto)]
    [InlineData(" gpu ", ExecutionProviderKind.Auto)]
    [InlineData("cpu", ExecutionProviderKind.Cpu)]
    [InlineData("cuda", ExecutionProviderKind.Cuda)]
    [InlineData("nvidia", ExecutionProviderKind.Cuda)]
    [InlineData("tensorrt", ExecutionProviderKind.Tensorrt)]
    [InlineData("tensor-rt", ExecutionProviderKind.Tensorrt)]
    [InlineData("tensor_rt", ExecutionProviderKind.Tensorrt)]
    [InlineData("trt", ExecutionProviderKind.Tensorrt)]
    [InlineData("webgpu", ExecutionProviderKind.WebGpu)]
    [InlineData("web-gpu", ExecutionProviderKind.WebGpu)]
    [InlineData("wgpu", ExecutionProviderKind.WebGpu)]
    [InlineData("vulkan", ExecutionProviderKind.WebGpu)]
    [InlineData("amd", ExecutionProviderKind.WebGpu)]
    [InlineData("openvino", ExecutionProviderKind.OpenVino)]
    [InlineData("open_vino", ExecutionProviderKind.OpenVino)]
    [InlineData("ov", ExecutionProviderKind.OpenVino)]
    [InlineData("intel", ExecutionProviderKind.OpenVino)]
    public void TryParse_AcceptsCanonicalNamesAndAliases(string input, ExecutionProviderKind expected)
    {
        bool parsed = ExecutionProviderParser.TryParse(input, out var actual);

        Assert.True(parsed);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("directml")]
    [InlineData("dml")]
    [InlineData("rocm")]
    [InlineData("migraphx")]
    [InlineData("coreml")]
    [InlineData("plugin")]
    [InlineData("unknown-provider")]
    public void TryParse_RejectsEmptyRemovedOrUnknownValues(string? input)
    {
        Assert.False(ExecutionProviderParser.TryParse(input, out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ParseOrThrow_ReturnsAutoForNullOrWhitespace(string? input)
    {
        Assert.Equal(ExecutionProviderKind.Auto, ExecutionProviderParser.ParseOrThrow(input));
    }

    [Fact]
    public void ParseOrThrow_ThrowsArgumentExceptionForUnknownValue()
    {
        var ex = Assert.Throws<ArgumentException>(() => ExecutionProviderParser.ParseOrThrow("banana"));
        Assert.Contains("banana", ex.Message, StringComparison.Ordinal);
        Assert.Contains("cuda", ex.Message, StringComparison.Ordinal);
        Assert.Contains("webgpu", ex.Message, StringComparison.Ordinal);
        Assert.Contains("openvino", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ToCanonicalName_RoundTripsAllEnumValues()
    {
        foreach (var kind in Enum.GetValues<ExecutionProviderKind>())
        {
            string name = ExecutionProviderParser.ToCanonicalName(kind);
            Assert.True(ExecutionProviderParser.TryParse(name, out var parsed));
            Assert.Equal(kind, parsed);
        }
    }

    [Fact]
    public void ParseProviderOptions_ParsesMultipleEntriesAndValuesContainingEquals()
    {
        Assert.Null(ExecutionProviderParser.ParseProviderOptions(null));
        Assert.Null(ExecutionProviderParser.ParseProviderOptions("   "));

        var parsed = ExecutionProviderParser.ParseProviderOptions(" device_id = 1 ; arena_extend_strategy=kSameAsRequested; expr=a=b ; ");

        Assert.NotNull(parsed);
        Assert.Equal(3, parsed.Count);
        Assert.Equal("1", parsed["device_id"]);
        Assert.Equal("kSameAsRequested", parsed["arena_extend_strategy"]);
        Assert.Equal("a=b", parsed["expr"]);
    }

    [Theory]
    [InlineData("missing_equals")]
    [InlineData("=value")]
    [InlineData("   =value")]
    public void ParseProviderOptions_ThrowsFormatExceptionOnMalformedEntry(string raw)
    {
        Assert.Throws<FormatException>(() => ExecutionProviderParser.ParseProviderOptions(raw));
    }

    [Fact]
    public void BuildCandidateChain_CpuAlwaysReturnsCpuOnly()
    {
        var options = new ExecutionProviderOptions { Provider = ExecutionProviderKind.Cpu };

        var chain = ExecutionProviderConfigurator.BuildCandidateChain(
            options,
            [ExecutionProviderConfigurator.CudaProviderName, ExecutionProviderConfigurator.CpuProviderName],
            hasWebGpuPlugin: true,
            hasOpenVinoPlugin: true);

        Assert.Equal([ExecutionProviderKind.Cpu], chain);
    }

    [Fact]
    public void BuildCandidateChain_AutoCpuOnlyReturnsCpu()
    {
        var chain = ExecutionProviderConfigurator.BuildCandidateChain(
            new ExecutionProviderOptions { Provider = ExecutionProviderKind.Auto },
            [ExecutionProviderConfigurator.CpuProviderName],
            hasWebGpuPlugin: false,
            hasOpenVinoPlugin: false);

        Assert.Equal([ExecutionProviderKind.Cpu], chain);
    }

    [Fact]
    public void BuildCandidateChain_AutoOrdersAcceleratorsAndExcludesTensorRt()
    {
        var chain = ExecutionProviderConfigurator.BuildCandidateChain(
            new ExecutionProviderOptions { Provider = ExecutionProviderKind.Auto },
            [
                ExecutionProviderConfigurator.CpuProviderName,
                ExecutionProviderConfigurator.TensorrtProviderName,
                ExecutionProviderConfigurator.CudaProviderName,
            ],
            hasWebGpuPlugin: true,
            hasOpenVinoPlugin: true);

        Assert.Equal(
            [
                ExecutionProviderKind.Cuda,
                ExecutionProviderKind.WebGpu,
                ExecutionProviderKind.OpenVino,
                ExecutionProviderKind.Cpu,
            ],
            chain);
        Assert.DoesNotContain(ExecutionProviderKind.Tensorrt, chain);
    }

    [Fact]
    public void BuildCandidateChain_ExplicitProviderRespectsFallbackToCpu()
    {
        var withFallback = ExecutionProviderConfigurator.BuildCandidateChain(
            new ExecutionProviderOptions { Provider = ExecutionProviderKind.Tensorrt, FallbackToCpu = true },
            [],
            hasWebGpuPlugin: false,
            hasOpenVinoPlugin: false);
        Assert.Equal([ExecutionProviderKind.Tensorrt, ExecutionProviderKind.Cpu], withFallback);

        var withoutFallback = ExecutionProviderConfigurator.BuildCandidateChain(
            new ExecutionProviderOptions { Provider = ExecutionProviderKind.Tensorrt, FallbackToCpu = false },
            [],
            hasWebGpuPlugin: false,
            hasOpenVinoPlugin: false);
        Assert.Equal([ExecutionProviderKind.Tensorrt], withoutFallback);
    }

    [Fact]
    public void SelectDeviceIndex_ValidatesBounds()
    {
        Assert.Equal(0, ExecutionProviderConfigurator.SelectDeviceIndex(1, 0));
        Assert.Equal(2, ExecutionProviderConfigurator.SelectDeviceIndex(3, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExecutionProviderConfigurator.SelectDeviceIndex(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExecutionProviderConfigurator.SelectDeviceIndex(2, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExecutionProviderConfigurator.SelectDeviceIndex(2, 2));
    }

    [Fact]
    public void GetAvailableExecutionProviders_IncludesCpuExecutionProvider()
    {
        var providers = ExecutionProviderConfigurator.GetAvailableExecutionProviders();
        Assert.Contains(ExecutionProviderConfigurator.CpuProviderName, providers);
    }

    [Fact]
    public void CreateSessionOptions_CpuReturnsValidSessionOptions()
    {
        var options = new TranslationOptions
        {
            ModelDirectory = "/nonexistent",
            ExecutionProvider = new ExecutionProviderOptions { Provider = ExecutionProviderKind.Cpu },
        };

        using var sessionOptions = ExecutionProviderConfigurator.CreateSessionOptions(
            options,
            ExecutionProviderKind.Cpu,
            out string activeProvider);

        Assert.NotNull(sessionOptions);
        Assert.Equal(ExecutionProviderConfigurator.CpuProviderName, activeProvider);
    }

    [Fact]
    public void CreateSessionOptions_UnavailableGpuProvidersThrowExpectedException()
    {
        var options = new TranslationOptions { ModelDirectory = "/nonexistent" };

        Assert.Throws<InvalidOperationException>(() =>
            ExecutionProviderConfigurator.CreateSessionOptions(options, ExecutionProviderKind.Cuda, out _));
        Assert.Throws<FileNotFoundException>(() =>
            ExecutionProviderConfigurator.CreateSessionOptions(options, ExecutionProviderKind.WebGpu, out _));
        Assert.Throws<InvalidOperationException>(() =>
            ExecutionProviderConfigurator.CreateSessionOptions(options, ExecutionProviderKind.OpenVino, out _));
    }
}
