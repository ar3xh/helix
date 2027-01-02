using Helix.Core.Archive;
using Helix.Core.Extraction;

namespace Helix.Core.Install;

/// <summary>One file from an unpacked archive that goes into the tools folder, with its path there.</summary>
public sealed record HelperFile(string Source, string Destination);

/// <summary>One archive to unpack, with the helper files that go into the tools folder afterwards.</summary>
public sealed record PlannedArchive(ArchiveInfo Archive, IReadOnlyList<HelperFile> HelperFiles);

/// <summary>The extraction order and the codec helper programs the archives need.</summary>
public sealed class ExtractionPlan
{
    public ExtractionPlan(
        IReadOnlyList<PlannedArchive> Archives,
        IReadOnlyList<string> NeededHelpers,
        IReadOnlyList<string> MissingHelpers)
    {
        this.Archives = Archives;
        this.NeededHelpers = NeededHelpers;
        this.MissingHelpers = MissingHelpers;
    }

    /// <summary>Archives in extraction order: helper archives come before the archives that call them.</summary>
    public IReadOnlyList<PlannedArchive> Archives { get; }

    /// <summary>Helper programs that the codec chains call and that the tools folder did not have yet.</summary>
    public IReadOnlyList<string> NeededHelpers { get; }

    /// <summary>Needed helper programs that no readable archive contains. Extraction cannot work until they are there.</summary>
    public IReadOnlyList<string> MissingHelpers { get; }
}

/// <summary>
/// Plans the extraction order and the codec helper programs.
///
/// FreeArc archives call external codec programs (srep, lolz, or repack tools named in arc.ini
/// such as rpf.exe, ttpf.exe, awc.exe or xt3a\xtool.exe). unarc starts them from the tools folder,
/// so the program and the files in its folder must be there before the archive that calls it.
/// Some repacks keep those helpers inside one of the .bin archives instead of the setup's tools
/// folder. This class reads the codec chains of every archive, finds which helpers the tools
/// folder lacks, finds the archive that holds each helper (exact path, or the same path under a
/// subfolder), moves that archive to the front, and lists the files to copy into the tools folder.
/// When a helper is in no archive, it is reported in <see cref="ExtractionPlan.MissingHelpers"/>
/// so the installer can stop with a clear message before it unpacks anything.
/// </summary>
public static class ArchiveOrder
{
    /// <param name="archives">Archives in natural order (01.bin, 02.bin, ...).</param>
    /// <param name="toolsDirectory">Folder with arc.ini and the codec helpers (tmp folder read from setup.exe).</param>
    /// <param name="arcIniPath">Path of the extracted arc.ini, or null when the setup has none.</param>
    /// <param name="targetDirectory">Install folder. Helpers left there by an earlier run count as found.</param>
    /// <param name="preferredOrder">Archive names in the order the user picked. Null keeps the natural order.</param>
    public static ExtractionPlan Plan(
        IReadOnlyList<ArchiveInfo> archives,
        string toolsDirectory,
        string? arcIniPath,
        string? targetDirectory = null,
        IReadOnlyList<string>? preferredOrder = null)
    {
        IReadOnlyDictionary<string, string> unpackers = ArcIni.ReadUnpackers(arcIniPath);
        int count = archives.Count;

        // Helper programs that each archive's codec chains call and that the tools folder lacks.
        var needed = new List<string>[count];
        for (int i = 0; i < count; i++)
        {
            var missing = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string method in archives[i].BlockMethods ?? Array.Empty<string>())
            {
                foreach (string step in method.Split('+'))
                {
                    string name = step.Trim();
                    int colon = name.IndexOf(':');
                    if (colon >= 0)
                    {
                        name = name[..colon];
                    }

                    if (unpackers.TryGetValue(name, out string? program)
                        && !File.Exists(Path.Combine(toolsDirectory, program)))
                    {
                        missing.Add(program);
                    }
                }
            }

            needed[i] = missing.ToList();
        }

        // Where a helper program sits inside a setup archive: exact path first, then the same path
        // under a subfolder (for example "tools/rpf.exe" for "rpf.exe").
        (int Archive, string Source, bool Suffix) FindProvider(string program)
        {
            for (int i = 0; i < count; i++)
            {
                if (archives[i].Entries is { } entries
                    && entries.Any(e => !e.IsDirectory && e.RelativePath.Equals(program, StringComparison.OrdinalIgnoreCase)))
                {
                    return (i, program, false);
                }
            }

            string suffix = "/" + program;
            for (int i = 0; i < count; i++)
            {
                if (archives[i].Entries is { } entries)
                {
                    ArchiveEntry? match = entries.FirstOrDefault(
                        e => !e.IsDirectory && e.RelativePath.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
                    if (match is not null)
                    {
                        return (i, match.RelativePath, true);
                    }
                }
            }

            return (-1, "", false);
        }

        var allNeeded = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var missingHelpers = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var providers = new Dictionary<string, (int Archive, string Source, bool Suffix)>(StringComparer.OrdinalIgnoreCase);
        foreach (List<string> list in needed)
        {
            foreach (string program in list)
            {
                allNeeded.Add(program);
                if (providers.ContainsKey(program))
                {
                    continue;
                }

                (int Archive, string Source, bool Suffix) provider = FindProvider(program);
                if (provider.Archive >= 0)
                {
                    providers[program] = provider;
                }
                else if (!ExistsInTarget(targetDirectory, program))
                {
                    // A helper that an earlier run already unpacked into the game folder (for
                    // example from a helper archive that is now deleted) is still usable.
                    missingHelpers.Add(program);
                }
            }
        }

        // Depth-first: unpack the provider of a needed helper before the archive that calls it.
        var order = new List<int>(count);
        var state = new int[count];
        void Visit(int index)
        {
            if (state[index] != 0)
            {
                return;
            }

            state[index] = 1;
            foreach (string program in needed[index])
            {
                if (providers.TryGetValue(program, out (int Archive, string Source, bool Suffix) provider)
                    && provider.Archive != index
                    && state[provider.Archive] == 0)
                {
                    Visit(provider.Archive);
                }
            }

            state[index] = 2;
            order.Add(index);
        }

        // Start in the order the user picked, then add archives that were not in the list.
        var startOrder = new List<int>(count);
        if (preferredOrder is { Count: > 0 })
        {
            var used = new bool[count];
            foreach (string name in preferredOrder)
            {
                for (int i = 0; i < count; i++)
                {
                    if (!used[i] && archives[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    {
                        startOrder.Add(i);
                        used[i] = true;
                        break;
                    }
                }
            }

            for (int i = 0; i < count; i++)
            {
                if (!used[i])
                {
                    startOrder.Add(i);
                }
            }
        }
        else
        {
            for (int i = 0; i < count; i++)
            {
                startOrder.Add(i);
            }
        }

        foreach (int index in startOrder)
        {
            Visit(index);
        }

        // Files to copy into the tools folder for each provider archive: the helper program itself
        // and the files next to it (its folder holds DLLs, .ini files and other helper programs).
        var helperFiles = new List<HelperFile>[count];
        var seenDestinations = new HashSet<string>[count];
        for (int i = 0; i < count; i++)
        {
            helperFiles[i] = new List<HelperFile>();
            seenDestinations[i] = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        foreach (string program in allNeeded)
        {
            if (!providers.TryGetValue(program, out (int Archive, string Source, bool Suffix) provider))
            {
                continue;
            }

            int archiveIndex = provider.Archive;
            string srcFolder = FolderOf(provider.Source);
            string dstFolder = FolderOf(program);
            Add(archiveIndex, provider.Source, program);
            if (dstFolder.Length == 0 || srcFolder.Length == 0)
            {
                continue;
            }

            foreach (ArchiveEntry entry in archives[archiveIndex].Entries!)
            {
                if (entry.IsDirectory || !entry.RelativePath.StartsWith(srcFolder, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Add(archiveIndex, entry.RelativePath, dstFolder + entry.RelativePath[srcFolder.Length..]);
            }
        }

        void Add(int archiveIndex, string source, string destination)
        {
            if (seenDestinations[archiveIndex].Add(destination))
            {
                helperFiles[archiveIndex].Add(new HelperFile(source, destination));
            }
        }

        var planned = new List<PlannedArchive>(count);
        foreach (int index in order)
        {
            planned.Add(new PlannedArchive(archives[index], helperFiles[index]));
        }

        return new ExtractionPlan(planned, allNeeded.ToList(), missingHelpers.ToList());
    }

    private static bool ExistsInTarget(string? targetDirectory, string program) =>
        targetDirectory is not null
        && File.Exists(Path.Combine(targetDirectory, program.Replace('/', Path.DirectorySeparatorChar)));

    private static string FolderOf(string path)
    {
        int slash = path.LastIndexOf('/');
        return slash >= 0 ? path[..(slash + 1)] : "";
    }
}
