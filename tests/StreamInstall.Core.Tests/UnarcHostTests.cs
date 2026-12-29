using StreamInstall.Core.Extraction;
using Xunit;

namespace StreamInstall.Core.Tests;

public class UnarcHostTests
{
    private const long HundredMb = 100L * 1024 * 1024;

    [Fact]
    public void ComputeArchiveFraction_UsesWrittenMegabytes()
    {
        Assert.Equal(0.5, UnarcHost.ComputeArchiveFraction(HundredMb, 30, 100, 50), 3);
    }

    [Fact]
    public void ComputeArchiveFraction_NeverGoesAboveOne()
    {
        Assert.Equal(1.0, UnarcHost.ComputeArchiveFraction(HundredMb, 90, 100, 500), 3);
    }

    [Fact]
    public void ComputeArchiveFraction_ShowsASmallStartFromReadMegabytes()
    {
        // Before the first write, only 10% read gives min(0.01, 0.1 * 0.05) = 0.005.
        Assert.Equal(0.005, UnarcHost.ComputeArchiveFraction(HundredMb, 10, 100, -1), 4);
    }

    [Fact]
    public void ComputeArchiveFraction_IsZeroWhenTheUnpackedSizeIsUnknown()
    {
        Assert.Equal(0.0, UnarcHost.ComputeArchiveFraction(null, 10, 100, 50), 3);
    }
}
