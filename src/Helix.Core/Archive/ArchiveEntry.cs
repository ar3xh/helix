namespace Helix.Core.Archive;

/// <summary>One entry stored in an archive. RelativePath always uses forward slashes.</summary>
public sealed record ArchiveEntry(string RelativePath, long Size, bool IsDirectory);

/// <summary>File list, unpacked size and data block methods of one archive.</summary>
public sealed record ArchiveIndex(IReadOnlyList<ArchiveEntry> Files, long TotalBytes, IReadOnlyList<string> BlockMethods);
