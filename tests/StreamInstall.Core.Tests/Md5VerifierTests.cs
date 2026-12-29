using System.Security.Cryptography;
using System.Text;
using StreamInstall.Core.Archive;
using StreamInstall.Core.Verification;
using Xunit;

namespace StreamInstall.Core.Tests;

public class Md5VerifierTests : IDisposable
{
    private readonly string _tempDirectory;

    public Md5VerifierTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "stream-install-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void LoadList_ReadsHashesAndUsesTheFileName()
    {
        string listPath = Path.Combine(_tempDirectory, "fitgirl.md5");
        File.WriteAllText(listPath,
            "d41d8cd98f00b204e9800998ecf8427e *empty.txt\r\n" +
            "5D41402ABC4B2A76B9719D911017C592 *some\\folder\\hello.txt\r\n" +
            "not a hash line\r\n");

        Dictionary<string, string> table = Md5Verifier.LoadList(listPath);

        Assert.Equal("d41d8cd98f00b204e9800998ecf8427e", table["empty.txt"]);
        Assert.Equal("5d41402abc4b2a76b9719d911017c592", table["hello.txt"]);
        Assert.Equal(2, table.Count);
    }

    [Fact]
    public void LoadList_MissingFileGivesAnEmptyTable()
    {
        Assert.Empty(Md5Verifier.LoadList(Path.Combine(_tempDirectory, "missing.md5")));
    }

    [Fact]
    public void Verify_ChecksSizeAndMd5()
    {
        Directory.CreateDirectory(Path.Combine(_tempDirectory, "data"));
        File.WriteAllBytes(Path.Combine(_tempDirectory, "empty.txt"), Array.Empty<byte>());
        byte[] payload = Encoding.UTF8.GetBytes("hello stream install");
        File.WriteAllBytes(Path.Combine(_tempDirectory, "data", "hello.txt"), payload);
        string helloHash = Convert.ToHexString(MD5.HashData(payload)).ToLowerInvariant();

        var table = new Dictionary<string, string>
        {
            ["empty.txt"] = "d41d8cd98f00b204e9800998ecf8427e",
            ["hello.txt"] = helloHash,
        };
        var entries = new[]
        {
            new ArchiveEntry("data", 0, true),
            new ArchiveEntry("empty.txt", 0, false),
            new ArchiveEntry("data/hello.txt", payload.Length, false),
        };

        VerificationResult result = Md5Verifier.Verify(_tempDirectory, entries, table);

        Assert.Equal(2, result.Ok);
        Assert.Equal(0, result.Bad);
        Assert.Empty(result.BadNames);
        Assert.Empty(result.Missing);
    }

    [Fact]
    public void Verify_FindsBadHashMissingFileAndWrongSize()
    {
        File.WriteAllText(Path.Combine(_tempDirectory, "bad.txt"), "changed");
        File.WriteAllText(Path.Combine(_tempDirectory, "size.txt"), "short");
        var table = new Dictionary<string, string>
        {
            ["bad.txt"] = "5d41402abc4b2a76b9719d911017c592",
            ["size.txt"] = "0123456789abcdef0123456789abcdef",
        };
        var entries = new[]
        {
            new ArchiveEntry("bad.txt", 7, false),
            new ArchiveEntry("size.txt", 999, false),
            new ArchiveEntry("gone.txt", 1, false),
        };

        VerificationResult result = Md5Verifier.Verify(_tempDirectory, entries, table);

        Assert.Equal(0, result.Ok);
        Assert.Equal(1, result.Bad);
        Assert.Equal(new[] { "bad.txt" }, result.BadNames);
        Assert.Equal(new[] { "size.txt", "gone.txt" }, result.Missing);
    }

    [Fact]
    public void FindMissingOrWrongSize_ChecksOnlyFiles()
    {
        File.WriteAllText(Path.Combine(_tempDirectory, "ok.txt"), "12345");
        var entries = new[]
        {
            new ArchiveEntry("ok.txt", 5, false),
            new ArchiveEntry("missing.txt", 1, false),
            new ArchiveEntry("wrong.txt", 3, false),
        };
        File.WriteAllText(Path.Combine(_tempDirectory, "wrong.txt"), "12");

        List<string> missing = Md5Verifier.FindMissingOrWrongSize(_tempDirectory, entries);

        Assert.Equal(new[] { "missing.txt", "wrong.txt" }, missing);
    }

    [Fact]
    public void ResolveInside_RejectsPathsThatLeaveTheFolder()
    {
        Assert.Null(Md5Verifier.ResolveInside(_tempDirectory, "../outside.txt"));
        Assert.Null(Md5Verifier.ResolveInside(_tempDirectory, @"C:\Windows\win.ini"));
        Assert.NotNull(Md5Verifier.ResolveInside(_tempDirectory, "sub/file.bin"));
    }
}
