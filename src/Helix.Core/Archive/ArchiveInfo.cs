namespace Helix.Core.Archive;

/// <summary>One .bin archive of the setup folder. The index is null when it could not be read.</summary>
public sealed class ArchiveInfo
{
    public required string Name { get; init; }

    public required string FullPath { get; init; }

    public required long SizeBytes { get; init; }

    public IReadOnlyList<ArchiveEntry>? Entries { get; init; }

    public long? TotalBytes { get; init; }

    /// <summary>Compression method chains of the data blocks (from the directory block).</summary>
    public IReadOnlyList<string>? BlockMethods { get; init; }

    public bool IndexReadable => Entries is not null;
}
