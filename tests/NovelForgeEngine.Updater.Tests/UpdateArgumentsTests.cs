using NovelForgeEngine.Updater;

namespace NovelForgeEngine.Updater.Tests;

public sealed class UpdateArgumentsTests
{
    [Fact]
    public void TryParse_ValidArguments_Succeeds()
    {
        string[] args =
        [
            "--pid", "1234",
            "--package", "/tmp/update.tar.gz",
            "--target", "/opt/NovelForgeEngine",
            "--exe", "NovelForgeEngine.Desktop",
            "--cleanup", "/tmp/staging"
        ];

        bool parsed = UpdateArguments.TryParse(args, out UpdateArguments? result, out string error);

        Assert.True(parsed);
        Assert.Equal(string.Empty, error);
        Assert.NotNull(result);
        Assert.Equal(1234, result.ProcessId);
        Assert.Equal("/tmp/update.tar.gz", result.PackagePath);
        Assert.Equal("/opt/NovelForgeEngine", result.TargetDirectory);
        Assert.Equal("NovelForgeEngine.Desktop", result.ExecutableName);
        Assert.Equal("/tmp/staging", result.CleanupDirectory);
    }

    [Fact]
    public void BuildArgumentList_RoundTripsWithTryParse()
    {
        var original = new UpdateArguments(
            42,
            "/tmp/pkg.zip",
            "/portable/NovelForgeEngine",
            "NovelForgeEngine.Desktop.exe",
            "/tmp/cleanup");

        string[] argList = [.. UpdateArguments.BuildArgumentList(original)];
        bool parsed = UpdateArguments.TryParse(argList, out UpdateArguments? roundTripped, out string error);

        Assert.True(parsed);
        Assert.Equal(string.Empty, error);
        Assert.Equal(original, roundTripped);
    }

    [Theory]
    [InlineData(@"..\NovelForgeEngine.Desktop.exe")]
    [InlineData(@"sub\NovelForgeEngine.Desktop.exe")]
    [InlineData("sub/NovelForgeEngine.Desktop")]
    public void TryParse_ExecutableWithDirectorySegments_Fails(string executableName)
    {
        string[] args =
        [
            "--pid", "0",
            "--package", "/tmp/update.zip",
            "--target", "/apps/NovelForgeEngine",
            "--exe", executableName
        ];

        bool parsed = UpdateArguments.TryParse(args, out UpdateArguments? result, out string error);

        Assert.False(parsed);
        Assert.Null(result);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void TryParse_NegativePid_Fails()
    {
        string[] args =
        [
            "--pid", "-5",
            "--package", "/tmp/update.zip",
            "--target", "/apps/NovelForgeEngine",
            "--exe", "NovelForgeEngine.Desktop"
        ];

        bool parsed = UpdateArguments.TryParse(args, out UpdateArguments? result, out string error);

        Assert.False(parsed);
        Assert.Null(result);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void TryParse_MissingRequiredOption_Fails()
    {
        string[] args =
        [
            "--pid", "10",
            "--target", "/apps/NovelForgeEngine",
            "--exe", "NovelForgeEngine.Desktop"
        ];

        bool parsed = UpdateArguments.TryParse(args, out UpdateArguments? result, out string error);

        Assert.False(parsed);
        Assert.Null(result);
        Assert.Contains("--package", error, StringComparison.Ordinal);
    }
}
