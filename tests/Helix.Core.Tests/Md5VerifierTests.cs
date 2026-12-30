using System.Security.Cryptography;
using System.Text;
using Helix.Core.Archive;
using Helix.Core.Verification;
using Xunit;

namespace Helix.Core.Tests;

public class Md5VerifierTests : IDisposable
{
    private readonly string _tempDirectory;

    public Md5VerifierTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "helix-tests-" + Guid.NewGuid().ToString("N"));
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
    public void LoadList_MatchesHashesByPathNotByFileName()
    {
        string listPath = WriteList(
            "d41d8cd98f00b204e9800998ecf8427e *empty.txt\r\n" +
            "5D41402ABC4B2A76B9719D911017C592 *some\\folder\\hello.txt\r\n" +
            "not a hash line\r\n");

        Md5List list = Md5Verifier.LoadList(listPath);

        Assert.Equal(2, list.Count);
        Assert.Equal(new[] { "d41d8cd98f00b204e9800998ecf8427e" }, list.Match("empty.txt"));
        Assert.Equal(new[] { "5d41402abc4b2a76b9719d911017c592" }, list.Match("some/folder/hello.txt"));
        Assert.Empty(list.Match("other/hello.txt"));
        Assert.Empty(list.Match("missing.txt"));
    }

    [Fact]
    public void LoadList_GivesEachFolderItsOwnHashForTheSameFileName()
    {
        // Like Grand Theft Auto VI: three "ttdb_ui.ttpf" files in different folders with different hashes.
        string listPath = WriteList(
            "11111111111111111111111111111111 *..\\game\\data\\ttdb\\ui\\ttdb_ui.ttpf\r\n" +
            "22222222222222222222222222222222 *..\\game\\pack\\core\\data\\ttdb\\ui\\ttdb_ui.ttpf\r\n" +
            "33333333333333333333333333333333 *..\\game\\pack\\other\\data\\ttdb\\ui\\ttdb_ui.ttpf\r\n");

        Md5List list = Md5Verifier.LoadList(listPath);

        Assert.Equal(new[] { "11111111111111111111111111111111" }, list.Match("data/ttdb/ui/ttdb_ui.ttpf"));
        Assert.Equal(new[] { "22222222222222222222222222222222" }, list.Match("pack/core/data/ttdb/ui/ttdb_ui.ttpf"));
        Assert.Equal(new[] { "33333333333333333333333333333333" }, list.Match("pack/other/data/ttdb/ui/ttdb_ui.ttpf"));
        // A path that fits more than one line takes the line with the shortest extra path.
        Assert.Equal(new[] { "11111111111111111111111111111111" }, list.Match("ttdb_ui.ttpf"));
    }

    [Fact]
    public void LoadList_MissingFileGivesAnEmptyList()
    {
        Assert.Equal(0, Md5Verifier.LoadList(Path.Combine(_tempDirectory, "missing.md5")).Count);
    }

    [Fact]
    public void Verify_ChecksSizeAndMd5()
    {
        Directory.CreateDirectory(Path.Combine(_tempDirectory, "data"));
        File.WriteAllBytes(Path.Combine(_tempDirectory, "empty.txt"), Array.Empty<byte>());
        byte[] payload = Encoding.UTF8.GetBytes("hello helix");
        File.WriteAllBytes(Path.Combine(_tempDirectory, "data", "hello.txt"), payload);
        string helloHash = Convert.ToHexString(MD5.HashData(payload)).ToLowerInvariant();
        Md5List list = Md5Verifier.LoadList(WriteList(
            "d41d8cd98f00b204e9800998ecf8427e *..\\game\\empty.txt\r\n" +
            helloHash + " *..\\game\\data\\hello.txt\r\n"));
        var entries = new[]
        {
            new ArchiveEntry("data", 0, true),
            new ArchiveEntry("empty.txt", 0, false),
            new ArchiveEntry("data/hello.txt", payload.Length, false),
        };

        VerificationResult result = Md5Verifier.Verify(_tempDirectory, entries, list);

        Assert.Equal(2, result.Ok);
        Assert.Equal(0, result.Bad);
        Assert.Empty(result.BadNames);
        Assert.Empty(result.Missing);
    }

    [Fact]
    public void Verify_AcceptsTheHashOfTheRightFolderAndRejectsAChangedFile()
    {
        Directory.CreateDirectory(Path.Combine(_tempDirectory, "pack", "story"));
        byte[] story = Encoding.UTF8.GetBytes("story content");
        File.WriteAllBytes(Path.Combine(_tempDirectory, "pack", "story", "data.bin"), story);
        byte[] other = Encoding.UTF8.GetBytes("other folder content");
        File.WriteAllBytes(Path.Combine(_tempDirectory, "data.bin"), other);
        Md5List list = Md5Verifier.LoadList(WriteList(
            Convert.ToHexString(MD5.HashData(story)).ToLowerInvariant() + " *..\\game\\pack\\story\\data.bin\r\n" +
            Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes("original"))).ToLowerInvariant() + " *..\\game\\data.bin\r\n"));
        var entries = new[]
        {
            new ArchiveEntry("pack/story/data.bin", story.Length, false),
            new ArchiveEntry("data.bin", other.Length, false),
        };

        VerificationResult result = Md5Verifier.Verify(_tempDirectory, entries, list);

        Assert.Equal(1, result.Ok);
        Assert.Equal(1, result.Bad);
        Assert.Equal(new[] { "data.bin" }, result.BadNames);
    }

    [Fact]
    public void Verify_FindsBadHashMissingFileAndWrongSize()
    {
        File.WriteAllText(Path.Combine(_tempDirectory, "bad.txt"), "changed");
        File.WriteAllText(Path.Combine(_tempDirectory, "size.txt"), "short");
        Md5List list = Md5Verifier.LoadList(WriteList(
            "5d41402abc4b2a76b9719d911017c592 *bad.txt\r\n" +
            "0123456789abcdef0123456789abcdef *size.txt\r\n"));
        var entries = new[]
        {
            new ArchiveEntry("bad.txt", 7, false),
            new ArchiveEntry("size.txt", 999, false),
            new ArchiveEntry("gone.txt", 1, false),
        };

        VerificationResult result = Md5Verifier.Verify(_tempDirectory, entries, list);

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

    private string WriteList(string text)
    {
        string path = Path.Combine(_tempDirectory, "fitgirl.md5");
        File.WriteAllText(path, text);
        return path;
    }
}
