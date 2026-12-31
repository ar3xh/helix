using Helix.Core.Updates;
using Xunit;

namespace Helix.Core.Tests;

public class UpdateCheckerTests
{
    private const string ReleaseJson = """
        {
          "tag_name": "v1.2.0",
          "html_url": "https://github.com/ar3xh/helix/releases/tag/v1.2.0",
          "body": "Faster retries.",
          "draft": false,
          "prerelease": false
        }
        """;

    [Fact]
    public void ParseLatestRelease_ReturnsANewerRelease()
    {
        UpdateInfo? info = UpdateChecker.ParseLatestRelease(ReleaseJson, new Version(1, 1, 0));

        Assert.NotNull(info);
        Assert.Equal(new Version(1, 2, 0), info!.Version);
        Assert.Equal("v1.2.0", info.Tag);
        Assert.Equal("https://github.com/ar3xh/helix/releases/tag/v1.2.0", info.ReleaseUrl);
        Assert.Equal("Faster retries.", info.Notes);
    }

    [Fact]
    public void ParseLatestRelease_IgnoresTheSameOrAnOlderRelease()
    {
        Assert.Null(UpdateChecker.ParseLatestRelease(ReleaseJson, new Version(1, 2, 0)));
        Assert.Null(UpdateChecker.ParseLatestRelease(ReleaseJson, new Version(1, 3, 0)));
    }

    [Fact]
    public void ParseLatestRelease_IgnoresDraftsAndPreReleases()
    {
        string draft = ReleaseJson.Replace("\"draft\": false", "\"draft\": true");
        string pre = ReleaseJson.Replace("\"prerelease\": false", "\"prerelease\": true");

        Assert.Null(UpdateChecker.ParseLatestRelease(draft, new Version(1, 0, 0)));
        Assert.Null(UpdateChecker.ParseLatestRelease(pre, new Version(1, 0, 0)));
    }

    [Fact]
    public void ParseLatestRelease_ReturnsNullForBadAnswers()
    {
        Assert.Null(UpdateChecker.ParseLatestRelease("not json", new Version(1, 0, 0)));
        Assert.Null(UpdateChecker.ParseLatestRelease("{}", new Version(1, 0, 0)));
        Assert.Null(UpdateChecker.ParseLatestRelease("[]", new Version(1, 0, 0)));
    }

    [Theory]
    [InlineData("v1.2.3", "1.2.3")]
    [InlineData("1.2.3", "1.2.3")]
    [InlineData("v2.0", "2.0.0")]
    [InlineData("v1.2.3-beta.1", "1.2.3")]
    public void ParseTag_ReadsReleaseTags(string tag, string expected)
    {
        Assert.Equal(Version.Parse(expected), UpdateChecker.ParseTag(tag));
    }

    [Fact]
    public void ParseTag_ReturnsNullForOtherText()
    {
        Assert.Null(UpdateChecker.ParseTag("latest"));
        Assert.Null(UpdateChecker.ParseTag(""));
    }

    [Fact]
    public void IsNewer_ComparesVersionsWithMissingParts()
    {
        Assert.True(UpdateChecker.IsNewer(new Version(1, 1), new Version(1, 0, 0)));
        Assert.False(UpdateChecker.IsNewer(new Version(1, 0), new Version(1, 0, 0)));
        Assert.True(UpdateChecker.IsNewer(new Version(2, 0, 0), new Version(1, 9, 9)));
    }

    [Fact]
    public void ParseLatestRelease_FindsTheSetupAsset()
    {
        string json = """
            {
              "tag_name": "v1.2.0",
              "html_url": "https://github.com/ar3xh/helix/releases/tag/v1.2.0",
              "draft": false,
              "prerelease": false,
              "assets": [
                {
                  "name": "Helix-win-x64.zip",
                  "browser_download_url": "https://example.test/Helix-win-x64.zip",
                  "size": 123,
                  "digest": "sha256:1111"
                },
                {
                  "name": "Helix-Setup-1.2.0.exe",
                  "browser_download_url": "https://example.test/Helix-Setup-1.2.0.exe",
                  "size": 4567,
                  "digest": "sha256:ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789"
                }
              ]
            }
            """;

        UpdateInfo? info = UpdateChecker.ParseLatestRelease(json, new Version(1, 1, 0));

        Assert.NotNull(info);
        Assert.Equal("https://example.test/Helix-Setup-1.2.0.exe", info!.SetupUrl);
        Assert.Equal("Helix-Setup-1.2.0.exe", info.SetupName);
        Assert.Equal(4567, info.SetupSize);
        Assert.Equal("abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789", info.SetupSha256);
    }

    [Fact]
    public void ParseLatestRelease_WorksWithoutASetupAsset()
    {
        UpdateInfo? info = UpdateChecker.ParseLatestRelease(ReleaseJson, new Version(1, 1, 0));

        Assert.NotNull(info);
        Assert.Null(info!.SetupUrl);
        Assert.Null(info.SetupSha256);
    }

    [Theory]
    [InlineData("Helix-Setup-1.2.0.exe", true)]
    [InlineData("helix-setup-1.2.0.EXE", true)]
    [InlineData("Helix-win-x64.zip", false)]
    [InlineData("Helix.exe", false)]
    public void IsSetupAssetName_MatchesOnlySetupFiles(string name, bool expected)
    {
        Assert.Equal(expected, UpdateChecker.IsSetupAssetName(name));
    }

    [Theory]
    [InlineData("sha256:ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef0123456789", "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789")]
    [InlineData("abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789", "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789")]
    [InlineData("sha256:1234", null)]
    [InlineData("md5:abcdef", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ParseSha256Digest_ReadsGitHubDigests(string? digest, string? expected)
    {
        Assert.Equal(expected, UpdateChecker.ParseSha256Digest(digest));
    }
}
