using NovelForgeEngine.Desktop.Services.Sidecar;

namespace NovelForgeEngine.Desktop.Tests;

public sealed class SidecarBinaryLocatorTests
{
    [Fact]
    public void Resolve_InRepositoryDevBuild_FindsCliExecutableAndRepoRoot()
    {
        var (exePath, workDir) = SidecarBinaryLocator.Resolve();

        if (exePath is null)
            Assert.Skip("NovelForgeEngine.Cli is not built in bin/Debug or bin/Release.");

        Assert.True(File.Exists(exePath), $"Resolved CLI executable does not exist: {exePath}");
        Assert.NotNull(workDir);
        Assert.True(Directory.Exists(workDir), $"Resolved working directory does not exist: {workDir}");
    }
}
