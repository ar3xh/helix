using System.Security.Cryptography;
using Helix.Core.Archive;

namespace Helix.Core.Verification;

/// <summary>Result of checking the files of one archive inside the target folder.</summary>
public sealed record VerificationResult(int Ok, int Bad, IReadOnlyList<string> BadNames, IReadOnlyList<string> Missing);

/// <summary>
/// MD5 hashes from a fitgirl.md5 list. A file is matched to its list line by path, not by file
/// name: a repack can have the same file name in different folders with different content.
/// </summary>
public sealed class Md5List
{
    private readonly (string Path, string Hash)[] _lines;

    internal Md5List((string Path, string Hash)[] lines)
    {
        _lines = lines;
    }

    /// <summary>Number of hash lines in the list.</summary>
    public int Count => _lines.Length;

    /// <summary>
    /// Returns the hashes of the list lines that match the given file path.
    /// fitgirl.md5 writes paths from another root (for example "..\game\data\ttdb\ui\x.ttpf"),
    /// so the file path "data/ttdb/ui/x.ttpf" matches that line. When several lines end with the
    /// file path, the line with the shortest extra path wins: "..\game\data\ttdb\ui\x.ttpf" for
    /// "data/ttdb/ui/x.ttpf", not "..\game\pack\core\data\ttdb\ui\x.ttpf". Lines that share the
    /// best match (for example two roots with the same length) all count.
    /// </summary>
    public List<string> Match(string relativePath)
    {
        string path = Md5Verifier.NormalizePath(relativePath);
        var hashes = new List<string>();
        int bestExtra = int.MaxValue;
        foreach ((string linePath, string hash) in _lines)
        {
            int extra;
            if (linePath.Equals(path, StringComparison.Ordinal))
            {
                extra = 0;
            }
            else if (linePath.EndsWith("/" + path, StringComparison.Ordinal))
            {
                extra = linePath.Length - path.Length;
            }
            else
            {
                continue;
            }

            if (extra < bestExtra)
            {
                bestExtra = extra;
                hashes.Clear();
            }

            if (extra == bestExtra)
            {
                hashes.Add(hash);
            }
        }

        return hashes;
    }
}

/// <summary>Checks unpacked files against their size in the archive and against a fitgirl.md5 list.</summary>
public static class Md5Verifier
{
    /// <summary>Reads a fitgirl.md5 file. Returns an empty list when the file does not exist.</summary>
    public static Md5List LoadList(string md5FilePath)
    {
        if (!File.Exists(md5FilePath))
        {
            return new Md5List(Array.Empty<(string, string)>());
        }

        var lines = new List<(string Path, string Hash)>();
        foreach (string rawLine in File.ReadLines(md5FilePath))
        {
            string line = rawLine.Trim();
            int separator = line.IndexOf(" *", StringComparison.Ordinal);
            if (separator < 0)
            {
                continue;
            }

            string digest = line[..separator].Trim();
            string path = line[(separator + 2)..];
            lines.Add((NormalizePath(path), digest.ToLowerInvariant()));
        }

        return new Md5List(lines.ToArray());
    }

    /// <summary>Checks every file entry of the archive: it must exist, have the right size, and match its MD5 when listed.</summary>
    public static VerificationResult Verify(
        string targetDirectory,
        IReadOnlyList<ArchiveEntry> entries,
        Md5List md5List,
        CancellationToken cancellationToken = default,
        Action<int, int>? onProgress = null)
    {
        int ok = 0;
        int bad = 0;
        var badNames = new List<string>();
        var missing = new List<string>();
        int totalFiles = entries.Count(e => !e.IsDirectory);
        int processed = 0;

        foreach (ArchiveEntry entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entry.IsDirectory)
            {
                continue;
            }

            string? fullPath = ResolveInside(targetDirectory, entry.RelativePath);
            var info = fullPath is null ? null : new FileInfo(fullPath);
            if (fullPath is null || info is null || !info.Exists || info.Length != entry.Size)
            {
                missing.Add(entry.RelativePath);
                processed++;
                onProgress?.Invoke(processed, totalFiles);
                continue;
            }

            List<string> wanted = md5List.Match(entry.RelativePath);
            if (wanted.Count > 0)
            {
                string actual;
                using (FileStream stream = File.OpenRead(fullPath))
                {
                    actual = Convert.ToHexString(MD5.HashData(stream)).ToLowerInvariant();
                }

                if (wanted.Contains(actual))
                {
                    ok++;
                }
                else
                {
                    bad++;
                    badNames.Add(entry.RelativePath);
                }
            }

            processed++;
            onProgress?.Invoke(processed, totalFiles);
        }

        return new VerificationResult(ok, bad, badNames, missing);
    }

    /// <summary>Lists files that are missing or have a different size than the archive index says.</summary>
    public static List<string> FindMissingOrWrongSize(
        string targetDirectory,
        IReadOnlyList<ArchiveEntry> entries,
        CancellationToken cancellationToken = default,
        Action<int, int>? onProgress = null)
    {
        var missing = new List<string>();
        int totalFiles = entries.Count(e => !e.IsDirectory);
        int processed = 0;
        foreach (ArchiveEntry entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entry.IsDirectory)
            {
                continue;
            }

            string? fullPath = ResolveInside(targetDirectory, entry.RelativePath);
            var info = fullPath is null ? null : new FileInfo(fullPath);
            if (fullPath is null || info is null || !info.Exists || info.Length != entry.Size)
            {
                missing.Add(entry.RelativePath);
            }

            processed++;
            onProgress?.Invoke(processed, totalFiles);
        }

        return missing;
    }

    /// <summary>Combines a target folder and a relative path. Returns null when the path would leave the folder.</summary>
    public static string? ResolveInside(string rootDirectory, string relativePath)
    {
        string root = Path.GetFullPath(rootDirectory);
        if (!root.EndsWith(Path.DirectorySeparatorChar))
        {
            root += Path.DirectorySeparatorChar;
        }

        string full = Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    /// <summary>Lower-case path with forward slashes, for comparisons.</summary>
    internal static string NormalizePath(string path) => path.Trim().Replace('\\', '/').ToLowerInvariant();
}
