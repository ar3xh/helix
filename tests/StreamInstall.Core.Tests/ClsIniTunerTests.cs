using StreamInstall.Core.Cls;
using Xunit;

namespace StreamInstall.Core.Tests;

public class ClsIniTunerTests
{
    [Theory]
    [InlineData("2048m", 16384, 2048)]
    [InlineData("2g", 16384, 2048)]
    [InlineData("75%-10m", 16384, 12278)]
    [InlineData("60%-2048m", 16384, 7782)]
    [InlineData("512k", 16384, 0)]
    [InlineData("100%", 4096, 4096)]
    public void EvaluateClsSize_ReadsClsIniValues(string expression, long physicalMb, long expected)
    {
        Assert.Equal(expected, ClsIniTuner.EvaluateClsSize(expression, physicalMb));
    }

    [Theory]
    [InlineData("lots")]
    [InlineData("1024x")]
    [InlineData("")]
    public void EvaluateClsSize_ReturnsNullForUnknownUnits(string expression)
    {
        Assert.Null(ClsIniTuner.EvaluateClsSize(expression, 16384));
    }

    [Fact]
    public void TuneText_LowersLimitsFillsTempPathsAndCapsThreads()
    {
        const string input =
            "[srep]\r\n" +
            "Memory=75%-10m\r\n" +
            "[magic2]\r\n" +
            "MaxMemoryUsage=75%-10m\r\n" +
            "MaxThreadsUsage=48\r\n" +
            "temp={app}\\tmp\r\n" +
            "[lollypop]\r\n" +
            "MaxMemoryUsage=2048m\r\n" +
            "[magic]\r\n" +
            "cache={app}\\cache\r\n" +
            "[srep]\r\n" +
            "Memory=256m\r\n";

        // available = 4096 MB: srep wants min(2048, 4096 / 4) = 1024, lolz wants 4096 / 3 = 1365.
        string output = ClsIniTuner.TuneText(input, @"D:\Game\.stream-install-tmp", 16384, 4096);

        Assert.Contains("[srep]\r\nMemory=1024m\r\n", output);
        Assert.Contains("[srep]\r\nMemory=256m\r\n", output); // a lower value from the installer is kept
        Assert.Contains("[magic2]\r\nMaxMemoryUsage=1365m\r\nMaxThreadsUsage=16\r\n", output);
        Assert.Contains("temp=D:\\Game\\.stream-install-tmp\\tmp\r\n", output);
        Assert.Contains("cache=D:\\Game\\.stream-install-tmp\\cache\r\n", output);
        Assert.Contains("[lollypop]\r\nMaxMemoryUsage=1706m\r\n", output); // 1365 * 5 / 4
        Assert.Contains("[magic]\r\nMaxMemoryUsage=1365m\r\n", output);    // section had no cap: one is added
        Assert.EndsWith("\r\n", output);
    }

    [Fact]
    public void TuneText_LeavesOtherSectionsAlone()
    {
        const string input = "[other]\r\nMemory=999m\r\nMaxMemoryUsage=999m\r\nMaxThreadsUsage=99\r\n";
        string output = ClsIniTuner.TuneText(input, @"C:\tmp", 16384, 4096);
        Assert.Equal(input, output);
    }
}
