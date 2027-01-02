using Helix.Core.Archive;
using Helix.Core.Extraction;
using Helix.Core.Install;
using Helix.Core.Tests.TestSupport;
using Xunit;

namespace Helix.Core.Tests;

public class ArchiveOrderTests : IDisposable
{
    private const string ArcIniText = """
        [External compressor:rzs]
        header = 0
        unpackcmd = rz-1.03.7-stdio.exe e -y $stdio$ <stdin> <stdout>

        [External compressor:xt3azp, xt3azpp]
        header    = 0
        unpackcmd = xt3a\xtool.exe decode -t100p -dm50p - - <stdin> <stdout>

        [External compressor:gta6rpf]
        header = 0
        unpackcmd = rpf.exe -t100p -m4g <stdin> <stdout>
        """;

    private readonly string _root;

    public ArchiveOrderTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "helix-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void ArcIni_MapsMethodsToUnpackPrograms()
    {
        IReadOnlyDictionary<string, string> map = ArcIni.ReadUnpackersText(ArcIniText);

        Assert.Equal(4, map.Count);
        Assert.Equal("rpf.exe", map["gta6rpf"]);
        Assert.Equal("xt3a/xtool.exe", map["xt3azp"]);
        Assert.Equal("xt3a/xtool.exe", map["XT3AZPP"]);
        Assert.Equal("rz-1.03.7-stdio.exe", map["rzs"]);
    }

    [Fact]
    public void ArcIni_AddsExeToCommandsWithoutExtension()
    {
        IReadOnlyDictionary<string, string> map = ArcIni.ReadUnpackersText(
            "[External compressor:rzwb]\nunpackcmd = rzw d f2 f1 1023 1023\n");

        Assert.Equal("rzw.exe", map["rzwb"]);
    }

    [Fact]
    public void Plan_FindsAHelperNamedWithoutExtensionInTheToolsFolder()
    {
        string tools = NewFolder("tools");
        File.WriteAllText(Path.Combine(tools, "rzw.exe"), "x");
        string arcIni = Path.Combine(NewFolder("setup"), "arc.ini");
        File.WriteAllText(arcIni, "[External compressor:rzwb]\nunpackcmd = rzw d f2 f1 1023 1023\n");

        ArchiveInfo gameArchive = Archive("fg-02.bin", "srep:m3zf+dispack070+delta+rzwb", ("a.dat", false));

        ExtractionPlan plan = ArchiveOrder.Plan(new[] { gameArchive }, tools, arcIni);

        Assert.Empty(plan.MissingHelpers);
        Assert.Empty(plan.NeededHelpers);
    }

    [Fact]
    public void ArcIni_IgnoresSectionsThatAreNotExternalCompressors()
    {
        IReadOnlyDictionary<string, string> map = ArcIni.ReadUnpackersText(
            "[External compressor:a]\nunpackcmd = a.exe x\n[Other]\nunpackcmd = b.exe y\n[External compressor:c]\nunpackcmd = $var.exe z\n");

        Assert.Equal(new[] { "a" }, map.Keys);
    }

    [Fact]
    public void Plan_UnpacksTheHelperArchiveFirstAndCopiesTheHelperFolder()
    {
        string tools = NewFolder("tools");
        File.WriteAllText(Path.Combine(tools, "rz-1.03.7-stdio.exe"), "x");
        string arcIni = Path.Combine(NewFolder("setup"), "arc.ini");
        File.WriteAllText(arcIni, ArcIniText);

        ArchiveInfo toolsArchive = Archive(
            "fg-06.bin",
            "dispack070+delta+rzs",
            ("rpf.exe", false),
            ("xt3a/xtool.exe", false),
            ("xt3a/zlibwapi.dll", false),
            ("unrelated.bin", false));
        ArchiveInfo gameArchive = Archive("fg-01.bin", "gta6rpf+xt3azp+srep:m3yf+magic2", ("pack/anim.rpf", false));

        ExtractionPlan plan = ArchiveOrder.Plan(new[] { gameArchive, toolsArchive }, tools, arcIni);

        Assert.Empty(plan.MissingHelpers);
        Assert.Equal(new[] { "rpf.exe", "xt3a/xtool.exe" }, plan.NeededHelpers);
        Assert.Equal(new[] { "fg-06.bin", "fg-01.bin" }, plan.Archives.Select(p => p.Archive.Name));
        Assert.Equal(
            new[] { new HelperFile("rpf.exe", "rpf.exe"), new HelperFile("xt3a/xtool.exe", "xt3a/xtool.exe"), new HelperFile("xt3a/zlibwapi.dll", "xt3a/zlibwapi.dll") },
            plan.Archives[0].HelperFiles);
        Assert.Empty(plan.Archives[1].HelperFiles);
    }

    [Fact]
    public void Plan_FindsAHelperInsideASubfolderOfAnArchive()
    {
        string tools = NewFolder("tools");
        string arcIni = Path.Combine(NewFolder("setup"), "arc.ini");
        File.WriteAllText(arcIni, ArcIniText);

        ArchiveInfo toolsArchive = Archive("02.bin", "lzma", ("tools/rpf.exe", false), ("tools/readme.txt", false));
        ArchiveInfo gameArchive = Archive("01.bin", "gta6rpf", ("pack/anim.rpf", false));

        ExtractionPlan plan = ArchiveOrder.Plan(new[] { gameArchive, toolsArchive }, tools, arcIni);

        Assert.Empty(plan.MissingHelpers);
        Assert.Equal(new[] { "02.bin", "01.bin" }, plan.Archives.Select(p => p.Archive.Name));
        Assert.Equal(new[] { new HelperFile("tools/rpf.exe", "rpf.exe") }, plan.Archives[0].HelperFiles);
    }

    [Fact]
    public void Plan_ReportsHelpersThatNoArchiveContains()
    {
        string tools = NewFolder("tools");
        string arcIni = Path.Combine(NewFolder("setup"), "arc.ini");
        File.WriteAllText(arcIni, ArcIniText);

        ArchiveInfo gameArchive = Archive("01.bin", "gta6rpf+xt3azp", ("pack/anim.rpf", false));

        ExtractionPlan plan = ArchiveOrder.Plan(new[] { gameArchive }, tools, arcIni);

        Assert.Equal(new[] { "rpf.exe", "xt3a/xtool.exe" }, plan.MissingHelpers);
        Assert.Equal(new[] { "01.bin" }, plan.Archives.Select(p => p.Archive.Name));
        Assert.Empty(plan.Archives[0].HelperFiles);
    }

    [Fact]
    public void Plan_KeepsTheNaturalOrderWhenTheHelpersAreInTheToolsFolder()
    {
        string tools = NewFolder("tools");
        Directory.CreateDirectory(Path.Combine(tools, "xt3a"));
        foreach (string name in new[] { "rpf.exe", "rz-1.03.7-stdio.exe", "xt3a/xtool.exe" })
        {
            File.WriteAllText(Path.Combine(tools, name), "x");
        }

        string arcIni = Path.Combine(NewFolder("setup"), "arc.ini");
        File.WriteAllText(arcIni, ArcIniText);

        ArchiveInfo toolsArchive = Archive("fg-06.bin", "dispack070+delta+rzs", ("rpf.exe", false));
        ArchiveInfo gameArchive = Archive("fg-01.bin", "gta6rpf+xt3azp+srep:m3yf+magic2", ("pack/anim.rpf", false));

        ExtractionPlan plan = ArchiveOrder.Plan(new[] { gameArchive, toolsArchive }, tools, arcIni);

        Assert.Empty(plan.MissingHelpers);
        Assert.Empty(plan.NeededHelpers);
        Assert.Equal(new[] { "fg-01.bin", "fg-06.bin" }, plan.Archives.Select(p => p.Archive.Name));
        Assert.All(plan.Archives, p => Assert.Empty(p.HelperFiles));
    }

    [Fact]
    public void Plan_UsesHelpersLeftInTheTargetFolder()
    {
        // After a failed run the helper archive may be deleted already, but its files are in the game folder.
        string tools = NewFolder("tools");
        string target = NewFolder("game");
        File.WriteAllText(Path.Combine(target, "rpf.exe"), "x");
        Directory.CreateDirectory(Path.Combine(target, "xt3a"));
        File.WriteAllText(Path.Combine(target, "xt3a", "xtool.exe"), "x");
        File.WriteAllText(Path.Combine(target, "xt3a", "readme.txt"), "x");
        string arcIni = Path.Combine(NewFolder("setup"), "arc.ini");
        File.WriteAllText(arcIni, ArcIniText);

        ArchiveInfo gameArchive = Archive("fg-02.bin", "gta6rpf+xt3azp+srep:m3yf+magic2", ("data/a.dat", false));

        ExtractionPlan plan = ArchiveOrder.Plan(new[] { gameArchive }, tools, arcIni, target);

        Assert.Empty(plan.MissingHelpers);
        Assert.Equal(new[] { "rpf.exe", "xt3a/xtool.exe" }, plan.NeededHelpers);
        Assert.Equal(new[] { "fg-02.bin" }, plan.Archives.Select(p => p.Archive.Name));
        Assert.Empty(plan.Archives[0].HelperFiles);
    }

    [Fact]
    public void Plan_UsesThePreferredOrder()
    {
        string tools = NewFolder("tools");
        ArchiveInfo first = Archive("fg-01.bin", "lzma", ("a.dat", false));
        ArchiveInfo second = Archive("fg-02.bin", "lzma", ("b.dat", false));

        ExtractionPlan plan = ArchiveOrder.Plan(new[] { first, second }, tools, null, null, new[] { "fg-02.bin", "fg-01.bin" });

        Assert.Equal(new[] { "fg-02.bin", "fg-01.bin" }, plan.Archives.Select(p => p.Archive.Name));
    }

    [Fact]
    public void Plan_KeepsHelperArchiveBeforeThePreferredArchive()
    {
        string tools = NewFolder("tools");
        string arcIni = Path.Combine(NewFolder("setup"), "arc.ini");
        File.WriteAllText(arcIni, ArcIniText);

        ArchiveInfo toolsArchive = Archive("fg-06.bin", "lzma", ("rpf.exe", false));
        ArchiveInfo gameArchive = Archive("fg-01.bin", "gta6rpf", ("pack/anim.rpf", false));

        ExtractionPlan plan = ArchiveOrder.Plan(new[] { gameArchive, toolsArchive }, tools, arcIni, null, new[] { "fg-01.bin", "fg-06.bin" });

        Assert.Equal(new[] { "fg-06.bin", "fg-01.bin" }, plan.Archives.Select(p => p.Archive.Name));
    }

    [Fact]
    public void Plan_WorksWithoutAnArcIni()
    {
        ArchiveInfo a = Archive("01.bin", "lzma", ("a.bin", false));

        ExtractionPlan plan = ArchiveOrder.Plan(new[] { a }, NewFolder("tools"), null);

        Assert.Single(plan.Archives);
        Assert.Empty(plan.NeededHelpers);
        Assert.Empty(plan.MissingHelpers);
        Assert.Empty(plan.Archives[0].HelperFiles);
    }

    [Fact]
    public void ReadIndex_ExposesTheBlockMethods()
    {
        string path = Path.Combine(_root, "stored.bin");
        File.WriteAllBytes(path, ArCBuilder.BuildStoringArchive(new (string, long, bool)[] { ("a.bin", 1, false) }));

        ArchiveIndex index = FreeArcArchiveReader.ReadIndex(path);

        Assert.Equal(new[] { "storing" }, index.BlockMethods);
    }

    private static ArchiveInfo Archive(string name, string methods, params (string Path, bool IsDirectory)[] entries) =>
        new()
        {
            Name = name,
            FullPath = Path.Combine("setup", name),
            SizeBytes = 100,
            Entries = entries.Select(e => new ArchiveEntry(e.Path, e.IsDirectory ? 0 : 10, e.IsDirectory)).ToList(),
            TotalBytes = 10,
            BlockMethods = new[] { methods },
        };

    private string NewFolder(string name)
    {
        string path = Path.Combine(_root, name);
        Directory.CreateDirectory(path);
        return path;
    }
}
