using NovelForgeEngine.Cli.Configuration;

namespace NovelForgeEngine.Cli.Tests;

/// <summary>
/// Unit tests for <see cref="CliArgumentParser"/>.
/// </summary>
public sealed class CliArgumentParserTests
{
    [Fact]
    public void Parse_NoArgs_ReturnsDefaults()
    {
        var (options, error) = CliArgumentParser.Parse([]);

        Assert.Null(error);
        Assert.NotNull(options);
        Assert.Equal("hachimi60", options.DefaultModel);
        Assert.Equal("fp32", options.DefaultDtype);
        Assert.Equal("models", options.ModelsRoot);
        Assert.Equal("dictionary", options.DictionaryRoot);
        Assert.Equal(0, options.IntraOpThreads);
        Assert.Equal(4, options.DefaultBatchSize);
        Assert.Equal(4, options.DefaultNumBeams);
        Assert.Equal(512, options.DefaultMaxNewTokens);
        Assert.Equal(1, options.MaxConcurrentInferences);
        Assert.False(options.PreloadDefaultModel);
        Assert.False(options.ShowHelp);
    }

    [Fact]
    public void Parse_AllFlags_SetsExpectedValues()
    {
        string[] args =
        [
            "--model", "Hachimi40",
            "--dtype", "INT8",
            "--models-dir", "/data/models",
            "--dictionary-dir", "/data/dict",
            "--threads", "6",
            "--batch-size", "8",
            "--num-beams", "2",
            "--max-new-tokens", "256",
            "--max-concurrency", "2",
            "--preload",
        ];

        var (options, error) = CliArgumentParser.Parse(args);

        Assert.Null(error);
        Assert.NotNull(options);
        Assert.Equal("hachimi40", options.DefaultModel);
        Assert.Equal("int8", options.DefaultDtype);
        Assert.Equal("/data/models", options.ModelsRoot);
        Assert.Equal("/data/dict", options.DictionaryRoot);
        Assert.Equal(6, options.IntraOpThreads);
        Assert.Equal(8, options.DefaultBatchSize);
        Assert.Equal(2, options.DefaultNumBeams);
        Assert.Equal(256, options.DefaultMaxNewTokens);
        Assert.Equal(2, options.MaxConcurrentInferences);
        Assert.True(options.PreloadDefaultModel);
    }

    [Theory]
    [InlineData("-h")]
    [InlineData("--help")]
    public void Parse_HelpFlag_SetsShowHelp(string flag)
    {
        var (options, error) = CliArgumentParser.Parse([flag]);

        Assert.Null(error);
        Assert.NotNull(options);
        Assert.True(options.ShowHelp);
    }

    [Theory]
    [InlineData("--unknown")]
    [InlineData("--model")]
    [InlineData("--threads", "-1")]
    [InlineData("--threads", "abc")]
    [InlineData("--batch-size", "0")]
    [InlineData("--num-beams", "0")]
    [InlineData("--max-new-tokens", "-5")]
    [InlineData("--max-concurrency", "0")]
    [InlineData("--models-dir", "   ")]
    public void Parse_InvalidArguments_ReturnsError(params string[] args)
    {
        var (options, error) = CliArgumentParser.Parse(args);

        Assert.Null(options);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }
}
