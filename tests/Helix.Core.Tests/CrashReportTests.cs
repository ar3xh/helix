using Helix.Core.Diagnostics;
using Xunit;

namespace Helix.Core.Tests;

public class CrashReportTests
{
    [Fact]
    public void BuildIssueUrl_ContainsTheVersionAndTheError()
    {
        string url = CrashReport.BuildIssueUrl("1.1.0", new InvalidOperationException("Something broke"));

        Assert.StartsWith(CrashReport.NewIssueUrl + "?", url);
        Assert.Contains("Helix%201.1.0", url);
        Assert.Contains("InvalidOperationException", url);
        Assert.Contains("Something%20broke", url);
        Assert.DoesNotContain("\n", url);
    }

    [Fact]
    public void BuildIssueUrl_ShortensLongErrors()
    {
        string url = CrashReport.BuildIssueUrl("1.1.0", new InvalidOperationException(new string('x', 10000)));

        Assert.True(url.Length < 8000);
        Assert.Contains("...", Uri.UnescapeDataString(url));
    }
}
