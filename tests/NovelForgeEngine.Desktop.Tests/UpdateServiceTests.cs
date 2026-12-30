using System.Text.Json;
using NovelForgeEngine.Desktop.Services.Updates;

namespace NovelForgeEngine.Desktop.Tests;

public sealed class UpdateServiceTests
{
    [Theory]
    [InlineData("desktop-v1.2.3", 1, 2, 3, 0, null)]
    [InlineData("v0.4.1", 0, 4, 1, 0, null)]
    [InlineData("desktop-v1.0.0-beta.1", 1, 0, 0, 0, "beta.1")]
    [InlineData("1.2.3.4+abc123", 1, 2, 3, 4, null)]
    public void ReleaseVersion_TryParse_ValidInputs_Succeeds(
        string input,
        int major,
        int minor,
        int patch,
        int revision,
        string? prerelease)
    {
        bool parsed = ReleaseVersion.TryParse(input, out ReleaseVersion version);

        Assert.True(parsed);
        Assert.Equal(major, version.Major);
        Assert.Equal(minor, version.Minor);
        Assert.Equal(patch, version.Patch);
        Assert.Equal(revision, version.Revision);
        Assert.Equal(prerelease, version.Prerelease);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("cli-v1.0.0")]
    [InlineData("1.2")]
    [InlineData("desktop-v1.2.x")]
    public void ReleaseVersion_TryParse_InvalidInputs_Fails(string input)
    {
        Assert.False(ReleaseVersion.TryParse(input, out _));
    }

    [Fact]
    public void ReleaseVersion_CompareTo_OrdersStableAbovePrerelease()
    {
        Assert.True(ReleaseVersion.TryParse("desktop-v1.0.0", out ReleaseVersion stable));
        Assert.True(ReleaseVersion.TryParse("desktop-v1.0.0-rc.1", out ReleaseVersion prerelease));
        Assert.True(ReleaseVersion.TryParse("desktop-v0.9.9", out ReleaseVersion older));

        Assert.True(stable > prerelease);
        Assert.True(prerelease > older);
    }

    [Fact]
    public void SelectLatestDesktopRelease_IgnoresCliDraftAndPrereleaseTags()
    {
        GitHubReleaseDto[] releases =
        [
            new GitHubReleaseDto
            {
                TagName = "cli-v9.9.9",
                HtmlUrl = "https://github.com/ngcsontrh/novel-forge-engine/releases/tag/cli-v9.9.9",
                Assets =
                [
                    new GitHubAssetDto
                    {
                        Name = "novelforge-engine-cli-v9.9.9-linux-x64.tar.gz",
                        BrowserDownloadUrl = "https://example.com/cli.tar.gz"
                    }
                ]
            },
            new GitHubReleaseDto
            {
                TagName = "desktop-v2.0.0-beta.1",
                Prerelease = true,
                HtmlUrl = "https://github.com/ngcsontrh/novel-forge-engine/releases/tag/desktop-v2.0.0-beta.1"
            },
            new GitHubReleaseDto
            {
                TagName = "desktop-v3.0.0",
                Draft = true,
                HtmlUrl = "https://github.com/ngcsontrh/novel-forge-engine/releases/tag/desktop-v3.0.0"
            },
            new GitHubReleaseDto
            {
                TagName = "desktop-v0.2.0",
                HtmlUrl = "https://github.com/ngcsontrh/novel-forge-engine/releases/tag/desktop-v0.2.0",
                Assets =
                [
                    new GitHubAssetDto
                    {
                        Name = "novelforge-engine-desktop-v0.2.0-linux-x64.tar.gz",
                        BrowserDownloadUrl = "https://example.com/desktop-linux.tar.gz"
                    },
                    new GitHubAssetDto
                    {
                        Name = "SHA256SUMS.txt",
                        BrowserDownloadUrl = "https://example.com/SHA256SUMS.txt"
                    }
                ]
            },
            new GitHubReleaseDto
            {
                TagName = "desktop-v0.1.0",
                HtmlUrl = "https://github.com/ngcsontrh/novel-forge-engine/releases/tag/desktop-v0.1.0"
            }
        ];

        UpdateReleaseInfo? selected = UpdateService.SelectLatestDesktopRelease(releases, "-linux-x64.tar.gz");

        Assert.NotNull(selected);
        Assert.Equal("desktop-v0.2.0", selected.TagName);
        Assert.Equal(new ReleaseVersion(0, 2, 0), selected.Version);
        Assert.Equal("novelforge-engine-desktop-v0.2.0-linux-x64.tar.gz", selected.PackageAssetName);
        Assert.Equal(new Uri("https://example.com/desktop-linux.tar.gz"), selected.PackageDownloadUrl);
        Assert.Equal(new Uri("https://example.com/SHA256SUMS.txt"), selected.ChecksumsDownloadUrl);
    }

    [Fact]
    public void TryFindExpectedSha256_ParsesStandardChecksumsFile()
    {
        const string hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        string checksums = $"""
            aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa  novelforge-engine-desktop-v0.2.0-win-x64.zip
            {hash}  novelforge-engine-desktop-v0.2.0-linux-x64.tar.gz
            """;

        bool found = UpdateService.TryFindExpectedSha256(
            checksums,
            "novelforge-engine-desktop-v0.2.0-linux-x64.tar.gz",
            out string actual);

        Assert.True(found);
        Assert.Equal(hash, actual);
    }

    [Fact]
    public void UpdateJsonSerializerContext_DeserializesReleaseArray()
    {
        const string json = """
            [
              {
                "tag_name": "desktop-v0.3.0",
                "html_url": "https://github.com/ngcsontrh/novel-forge-engine/releases/tag/desktop-v0.3.0",
                "draft": false,
                "prerelease": false,
                "assets": [
                  {
                    "name": "novelforge-engine-desktop-v0.3.0-win-x64.zip",
                    "browser_download_url": "https://example.com/win.zip"
                  }
                ]
              }
            ]
            """;

        GitHubReleaseDto[]? parsed = JsonSerializer.Deserialize(
            json,
            UpdateJsonSerializerContext.Default.GitHubReleaseDtoArray);

        Assert.NotNull(parsed);
        Assert.Single(parsed);
        Assert.Equal("desktop-v0.3.0", parsed[0].TagName);
        Assert.NotNull(parsed[0].Assets);
        Assert.Single(parsed[0].Assets!);
        Assert.Equal("novelforge-engine-desktop-v0.3.0-win-x64.zip", parsed[0].Assets![0].Name);
    }
}
