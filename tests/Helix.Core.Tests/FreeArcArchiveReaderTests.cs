using Helix.Core.Archive;
using Helix.Core.Tests.TestSupport;
using Xunit;

namespace Helix.Core.Tests;

public class FreeArcArchiveReaderTests : IDisposable
{
    private readonly string _tempDirectory;

    public FreeArcArchiveReaderTests()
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
    public void ReadIndex_ReadsAStoringArchive()
    {
        byte[] archive = ArCBuilder.BuildStoringArchive(new (string, long, bool)[]
        {
            ("game", 0, true),
            ("game/data", 0, true),
            ("game/data/level1.pak", 1000, false),
            ("game/data/level2.pak", 2500, false),
            ("readme.txt", 42, false),
        });
        string path = WriteArchive("storing.bin", archive);

        ArchiveIndex index = FreeArcArchiveReader.ReadIndex(path);

        Assert.True(FreeArcArchiveReader.HasSignature(path));
        Assert.Equal(3542, index.TotalBytes);
        Assert.Equal(
            new[] { "game/data/level1.pak", "game/data/level2.pak", "readme.txt" },
            index.Files.Select(f => f.RelativePath));
        Assert.All(index.Files, f => Assert.False(f.IsDirectory));
        Assert.Equal(new long[] { 1000, 2500, 42 }, index.Files.Select(f => f.Size));
        Assert.Equal(new[] { "storing" }, index.BlockMethods);
    }

    [Fact]
    public void ReadIndex_ReadsTheLzmaFixture()
    {
        string fixture = Path.Combine(AppContext.BaseDirectory, "TestData", "sample-lzma.bin");

        ArchiveIndex index = FreeArcArchiveReader.ReadIndex(fixture);

        Assert.Equal(777819, index.TotalBytes);
        Assert.Equal(
            new[] { "game/data/level1.pak", "game/data/level2.pak", "readme.txt" },
            index.Files.Select(f => f.RelativePath));
        Assert.Equal(new long[] { 123456, 654321, 42 }, index.Files.Select(f => f.Size));
    }

    [Fact]
    public void ReadIndex_RejectsRandomData()
    {
        string path = WriteArchive("random.bin", new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
        Assert.False(FreeArcArchiveReader.HasSignature(path));
        Assert.Throws<ArchiveFormatException>(() => FreeArcArchiveReader.ReadIndex(path));
    }

    [Fact]
    public void ReadIndex_RejectsAFileWithOnlyTheSignature()
    {
        string path = WriteArchive("sig.bin", "ArC\x01"u8.ToArray());
        Assert.True(FreeArcArchiveReader.HasSignature(path));
        Assert.Throws<ArchiveFormatException>(() => FreeArcArchiveReader.ReadIndex(path));
    }

    [Fact]
    public void ReadIndex_RejectsATruncatedArchive()
    {
        byte[] archive = ArCBuilder.BuildStoringArchive(new (string, long, bool)[] { ("a.bin", 10, false) });
        string path = WriteArchive("cut.bin", archive[..(archive.Length / 2)]);
        Assert.Throws<ArchiveFormatException>(() => FreeArcArchiveReader.ReadIndex(path));
    }

    [Fact]
    public void DecodeBlock_RejectsUnsupportedMethods()
    {
        var error = Assert.Throws<ArchiveFormatException>(() => FreeArcArchiveReader.DecodeBlock("srep:m3f+lzma", new byte[4], 4));
        Assert.Contains("Unsupported control block method", error.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(127)]
    [InlineData(128)]
    [InlineData(16383)]
    [InlineData(16384)]
    [InlineData(100000)]
    [InlineData(123456789012)]
    public void VarInt_RoundTrips(long value)
    {
        using var stream = new MemoryStream();
        ArCBuilder.VarInt(stream, value);
        byte[] bytes = stream.ToArray();
        int pos = 0;

        long decoded = FreeArcArchiveReader.ReadVarInt(bytes, ref pos);

        Assert.Equal(value, decoded);
        Assert.Equal(bytes.Length, pos);
    }

    private string WriteArchive(string name, byte[] content)
    {
        string path = Path.Combine(_tempDirectory, name);
        File.WriteAllBytes(path, content);
        return path;
    }
}
