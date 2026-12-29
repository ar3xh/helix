using StreamInstall.Core.Extraction;
using Xunit;

namespace StreamInstall.Core.Tests;

public class HostLineParserTests
{
    [Fact]
    public void Parse_ReadAndWriteLines()
    {
        HostLine read = HostLineParser.Parse("read 12 345 7");
        Assert.Equal(HostLineKind.Read, read.Kind);
        Assert.Equal(12, read.ReadMb);
        Assert.Equal(345, read.TotalMb);
        Assert.Equal(7, read.WriteMb);

        HostLine write = HostLineParser.Parse("write 12 345 99");
        Assert.Equal(HostLineKind.Write, write.Kind);
        Assert.Equal(99, write.WriteMb);
    }

    [Fact]
    public void Parse_FileErrorAndResult()
    {
        Assert.Equal(new HostLine(HostLineKind.File, Text: "data/file.pak"), HostLineParser.Parse("file data/file.pak"));
        Assert.Equal(new HostLine(HostLineKind.Error, Text: "-1 archive data corrupted"), HostLineParser.Parse("error -1 archive data corrupted"));
        Assert.Equal(new HostLine(HostLineKind.Result, Result: 0), HostLineParser.Parse("result 0"));
        Assert.Equal(new HostLine(HostLineKind.Result, Result: -7), HostLineParser.Parse("result -7"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("read 1 2")]
    [InlineData("result abc")]
    public void Parse_UnknownOrBrokenLinesBecomeOther(string line)
    {
        Assert.Equal(HostLineKind.Other, HostLineParser.Parse(line).Kind);
    }
}
