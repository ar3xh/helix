using StreamInstall.Core.Util;
using Xunit;

namespace StreamInstall.Core.Tests;

public class HumanSizeTests
{
    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1048576, "1.0 MB")]
    [InlineData(1908716038, "1.8 GB")]
    [InlineData(1099511627776, "1.0 TB")]
    public void Format_UsesReadableUnits(long bytes, string expected)
    {
        Assert.Equal(expected, HumanSize.Format(bytes));
    }
}
