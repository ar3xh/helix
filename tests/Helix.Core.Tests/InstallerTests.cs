using System.Security.Cryptography;
using Helix.Core.Archive;
using Helix.Core.Install;
using Helix.Core.Tests.TestSupport;
using Helix.Core.Verification;
using Xunit;

namespace Helix.Core.Tests;

public class InstallerTests : IDisposable
{
    private readonly string _root;

    public InstallerTests()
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
        Assert.False(Directory.Exists(Path.Combine(target, ".helix-tmp")));
        Assert.Contains(logs, l => l.Contains("Required tool not found"));
    }

    [Fact]
    public void OverallFraction_UsesTheArchiveWeights()
    {
        Assert.Equal(0.255, Installer.OverallFraction(0, 51, 100, 0.5), 6);
        Assert.Equal(1.0, Installer.OverallFraction(49, 51, 100, 1.0), 6);
        Assert.Equal(0.51, Installer.OverallFraction(0, 51, 100, 1.0), 6);
        Assert.Equal(0.51, Installer.OverallFraction(51, 49, 100, 0.0), 6);
    }

    [Fact]
    public void CheckArchiveFiles_PassesWhenEveryFileIsAlreadyInPlace()
    {
        string target = NewFolder("game");
        string data = Path.Combine(target, "data");
        Directory.CreateDirectory(data);
        string file = Path.Combine(data, "a.bin");
        File.WriteAllText(file, "hello");
        string hash = Convert.ToHexString(MD5.HashData(File.ReadAllBytes(file))).ToLowerInvariant();
        string md5File = Path.Combine(_root, "fitgirl.md5");
        File.WriteAllText(md5File, hash + " *..\\game\\data\\a.bin");
        Md5List list = Md5Verifier.LoadList(md5File);
        ArchiveInfo archive = new()
        {
            Name = "01.bin",
            FullPath = Path.Combine(_root, "01.bin"),
            SizeBytes = 10,
            TotalBytes = 5,
            Entries = new List<ArchiveEntry> { new("data/a.bin", 5, false) },
        };

        VerificationResult complete = Installer.CheckArchiveFiles(target, archive, list, verify: true);

        Assert.Empty(complete.Missing);
        Assert.Equal(0, complete.Bad);
        Assert.Equal(1, complete.Ok);

        // Same size, different content: the MD5 check catches it and the archive is unpacked again.
        File.WriteAllText(file, "HELLO");
        VerificationResult bad = Installer.CheckArchiveFiles(target, archive, list, verify: true);
        Assert.Empty(bad.Missing);
        Assert.Equal(1, bad.Bad);

        // A missing file also makes the archive incomplete.
        File.Delete(file);
        VerificationResult missing = Installer.CheckArchiveFiles(target, archive, list, verify: true);
        Assert.Equal(new[] { "data/a.bin" }, missing.Missing);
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
