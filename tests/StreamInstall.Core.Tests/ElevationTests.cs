using StreamInstall.Core.Platform;
using Xunit;

namespace StreamInstall.Core.Tests;

public class ElevationTests
{
    [Fact]
    public void QuoteArgument_LeavesSimpleValuesAlone()
    {
        Assert.Equal("--elevated", Elevation.QuoteArgument("--elevated"));
    }

    [Fact]
    public void QuoteArgument_QuotesSpacesAndTrailingBackslash()
    {
        Assert.Equal("\"C:\\Program Files\\Game\"", Elevation.QuoteArgument(@"C:\Program Files\Game"));
        Assert.Equal("\"C:\\My Folder\\\\\"", Elevation.QuoteArgument(@"C:\My Folder\"));
        Assert.Equal("\"say \\\"hi\\\"\"", Elevation.QuoteArgument("say \"hi\""));
    }

    [Fact]
    public void JoinArguments_QuotesOnlyWhatNeedsIt()
    {
        string joined = Elevation.JoinArguments(new[] { "--setup", @"C:\Games\Until Then", "--elevated" });
        Assert.Equal("--setup \"C:\\Games\\Until Then\" --elevated", joined);
    }
}
