using StreamInstall.Core.Util;
using Xunit;

namespace StreamInstall.Core.Tests;

public class NaturalStringComparerTests
{
    [Fact]
    public void Sort_PutsNumbersInValueOrder()
    {
        var names = new List<string> { "10.bin", "2.bin", "01.bin", "fg-12.bin", "fg-3.bin" };
        names.Sort(NaturalStringComparer.Instance);

        Assert.Equal(new[] { "01.bin", "2.bin", "10.bin", "fg-3.bin", "fg-12.bin" }, names);
    }

    [Fact]
    public void Compare_IgnoresCase()
    {
        Assert.Equal(0, NaturalStringComparer.Instance.Compare("DATA.bin", "data.bin"));
    }

    [Fact]
    public void Compare_HandlesEmptyAndLeadingZeros()
    {
        Assert.True(NaturalStringComparer.Instance.Compare("a01", "a1") == 0);
        Assert.True(NaturalStringComparer.Instance.Compare("a", "a1") < 0);
    }
}
