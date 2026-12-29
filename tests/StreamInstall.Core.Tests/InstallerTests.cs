using StreamInstall.Core.Archive;
using StreamInstall.Core.Install;
using StreamInstall.Core.Tests.TestSupport;
using Xunit;

namespace StreamInstall.Core.Tests;

public class InstallerTests : IDisposable
{
    private readonly string _root;

    public InstallerTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "stream-install-tests-" + Guid.NewGuid().ToString("N"));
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
    public void Plan_FailsWhenTheFolderIsMissing()
    {
        Installer installer = CreateInstaller(Path.Combine(_root, "nope"), Path.Combine(_root, "target"));
        var error = Assert.Throws<InstallException>(() => installer.Plan());
        Assert.Contains("Setup folder not found", error.Message);
    }

    [Fact]
    public void Plan_FailsWithoutSetupExe()
    {
        string setup = NewFolder("setup");
        File.WriteAllBytes(Path.Combine(setup, "01.bin"), SampleArchive());
        Installer installer = CreateInstaller(setup, Path.Combine(_root, "target"));
        var error = Assert.Throws<InstallException>(() => installer.Plan());
        Assert.Contains("setup.exe was not found", error.Message);
    }

    [Fact]
    public void Plan_FailsWithoutBins()
    {
        string setup = NewFolder("setup");
        File.WriteAllText(Path.Combine(setup, "setup.exe"), "dummy");
        Installer installer = CreateInstaller(setup, Path.Combine(_root, "target"));
        var error = Assert.Throws<InstallException>(() => installer.Plan());
        Assert.Contains("No .bin archive files were found", error.Message);
    }

    [Fact]
    public void Plan_RejectsBinsThatAreNotFreeArcArchives()
    {
        string setup = NewFolder("setup");
        File.WriteAllText(Path.Combine(setup, "setup.exe"), "dummy");
        File.WriteAllText(Path.Combine(setup, "01.bin"), "not an archive");
        Installer installer = CreateInstaller(setup, Path.Combine(_root, "target"));
        var error = Assert.Throws<InstallException>(() => installer.Plan());
        Assert.Contains("01.bin is not a FreeArc archive", error.Message);
    }

    [Fact]
    public void Plan_SortsArchivesNaturallyAndReadsSizes()
    {
        string setup = NewFolder("setup");
        File.WriteAllText(Path.Combine(setup, "setup.exe"), "dummy");
        File.WriteAllBytes(Path.Combine(setup, "10.bin"), SampleArchive());
        File.WriteAllBytes(Path.Combine(setup, "02.bin"), SampleArchive());

        Installer installer = CreateInstaller(setup, Path.Combine(_root, "target"));
        IReadOnlyList<ArchiveInfo> archives = installer.Plan();

        Assert.Equal(new[] { "02.bin", "10.bin" }, archives.Select(a => a.Name));
        Assert.All(archives, a =>
        {
            Assert.True(a.IndexReadable);
            Assert.Equal(60, a.TotalBytes);
            Assert.Equal(new[] { "data/a.bin", "b.bin" }, a.Entries!.Select(e => e.RelativePath));
        });
        Assert.Equal(Path.Combine(setup, "setup.exe"), installer.SetupExePath);
    }

    [Fact]
    public void Plan_KeepsGoingWhenAnIndexCannotBeRead()
    {
        string setup = NewFolder("setup");
        File.WriteAllText(Path.Combine(setup, "setup.exe"), "dummy");
        File.WriteAllBytes(Path.Combine(setup, "01.bin"), new byte[] { (byte)'A', (byte)'r', (byte)'C', 1, 9, 9, 9, 9 });
        var notes = new List<string>();

        Installer installer = new(
            new InstallOptions { SetupDirectory = setup, TargetDirectory = Path.Combine(_root, "target") },
            toolsDirectory: Path.Combine(_root, "tools"),
            log: notes.Add);
        IReadOnlyList<ArchiveInfo> archives = installer.Plan();

        ArchiveInfo archive = Assert.Single(archives);
        Assert.False(archive.IndexReadable);
        Assert.Null(archive.TotalBytes);
        Assert.Contains(notes, n => n.Contains("index not readable"));
    }

    [Fact]
    public async Task RunAsync_KeepsTheArchiveWhenTheToolsAreMissing()
    {
        string setup = NewFolder("setup");
        File.WriteAllText(Path.Combine(setup, "setup.exe"), "dummy");
        string binPath = Path.Combine(setup, "01.bin");
        File.WriteAllBytes(binPath, SampleArchive());
        string target = Path.Combine(_root, "target");
        var logs = new List<string>();

        Installer installer = new(
            new InstallOptions { SetupDirectory = setup, TargetDirectory = target },
            toolsDirectory: Path.Combine(_root, "missing-tools"),
            log: line =>
            {
                lock (logs)
                {
                    logs.Add(line);
                }
            });

        InstallResult result = await installer.RunAsync(progress: null, onEvent: null, CancellationToken.None);

        Assert.Equal(InstallOutcome.Failed, result.Outcome);
        Assert.Equal(new[] { "01.bin" }, result.RemainingArchives);
        Assert.True(File.Exists(binPath));
        Assert.True(File.Exists(Path.Combine(setup, "setup.exe")));
        Assert.False(Directory.Exists(Path.Combine(target, ".stream-install-tmp")));
        Assert.Contains(logs, l => l.Contains("Required tool not found"));
    }

    private static byte[] SampleArchive() => ArCBuilder.BuildStoringArchive(new (string, long, bool)[]
    {
        ("data", 0, true),
        ("data/a.bin", 50, false),
        ("b.bin", 10, false),
    });

    private Installer CreateInstaller(string setup, string target) =>
        new(new InstallOptions { SetupDirectory = setup, TargetDirectory = target },
            toolsDirectory: Path.Combine(_root, "tools"),
            log: _ => { });

    private string NewFolder(string name)
    {
        string path = Path.Combine(_root, name);
        Directory.CreateDirectory(path);
        return path;
    }
}
