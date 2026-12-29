using System.Security.Cryptography;
using StreamInstall.Core.Archive;

namespace StreamInstall.Core.Verification;

/// <summary>Result of checking the files of one archive inside the target folder.</summary>
public sealed record VerificationResult(int Ok, int Bad, IReadOnlyList<string> BadNames, IReadOnlyList<string> Missing);

/// <summary>Checks unpacked files against their size in the archive and against a fitgirl.md5 list.</summary>
public static class Md5Verifier
{
    /// <summary>Finds a fitgirl.md5 file and returns a table of lower-case file name to MD5 hex text.</summary>
    public static Dictionary<string, string> LoadList(string md5FilePath)
    {
        var table = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(md5FilePath))
        {
            return table;
        }

        foreach (string rawLine in File.ReadLines(md5FilePath))
        {
            string line = rawLine.Trim();
            int separator = line.IndexOf(" *", StringComparison.Ordinal);
            if (separator < 0)
            {
                continue;
            }

            string digest = line[..separator].Trim();
            string name = LeafName(line[(separator + 2)..]);
            table[name] = digest.ToLowerInvariant();
        }

        return table;
    }

    /// <summary>Checks every file entry of the archive: it must exist, have the right size, and match its MD5 when listed.</summary>
    public static VerificationResult Verify(
        string targetDirectory,
        IReadOnlyList<ArchiveEntry> entries,
        IReadOnlyDictionary<string, string> md5Table,
        CancellationToken cancellationToken = default)
    {
        int ok = 0;
        int bad = 0;
        var badNames = new List<string>();
        var missing = new List<string>();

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
                continue;
            }

            if (md5Table.TryGetValue(LeafName(entry.RelativePath), out string? wanted))
            {
                string actual;
                using (FileStream stream = File.OpenRead(fullPath))
                {
                    actual = Convert.ToHexString(MD5.HashData(stream)).ToLowerInvariant();
                }

                if (actual == wanted)
                {
                    ok++;
                }
                else
                {
                    bad++;
                    badNames.Add(entry.RelativePath);
                }
            }
        }

        return new VerificationResult(ok, bad, badNames, missing);
    }

    /// <summary>Lists files that are missing or have a different size than the archive index says.</summary>
    public static List<string> FindMissingOrWrongSize(
        string targetDirectory,
        IReadOnlyList<ArchiveEntry> entries,
        CancellationToken cancellationToken = default)
    {
        var missing = new List<string>();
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

    private static string LeafName(string path)
    {
        string normalized = path.Replace('\\', '/');
        int slash = normalized.LastIndexOf('/');
        return (slash >= 0 ? normalized[(slash + 1)..] : normalized).ToLowerInvariant();
    }
}
