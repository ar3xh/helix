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
}
