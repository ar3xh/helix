using System.Diagnostics;
using System.Globalization;
using Helix.Core.Archive;
using Helix.Core.Cls;
using Helix.Core.Extraction;
using Helix.Core.Util;
using Helix.Core.Verification;

namespace Helix.Core.Install;

/// <summary>
/// Installs an Inno Setup + FreeArc setup folder: unpacks each .bin archive with the setup's own
/// tools, checks the files of that archive, deletes the archive, then moves to the next one.
/// Peak disk use stays close to the installed game plus one archive.
/// </summary>
public sealed class Installer
{
    public const long SafetyMarginBytes = 400L * 1024 * 1024;

    private const string WorkTmpFolderName = ".helix-tmp";
    private const string HostExeName = "unarc-host-x86.exe";
    private const string InnoExtractName = "innoextract.exe";

    private readonly InstallOptions _options;
    private readonly Action<string> _log;
    private readonly string _setupDirectory;
    private readonly string _targetDirectory;
    private string? _setupExe;
    private List<string> _binPaths = new();

    /// <param name="options">Folders and flags for the install.</param>
    /// <param name="toolsDirectory">Folder with innoextract.exe and unarc-host-x86.exe. Default: "bin" next to the app.</param>
    /// <param name="log">Receives human-readable log lines. Can be called from worker threads.</param>
    public Installer(InstallOptions options, string? toolsDirectory = null, Action<string>? log = null)
    {
        _options = options;
        ToolsDirectory = toolsDirectory ?? Path.Combine(AppContext.BaseDirectory, "bin");
        _log = log ?? (_ => { });
        _setupDirectory = Path.GetFullPath(options.SetupDirectory);
        _targetDirectory = Path.GetFullPath(options.TargetDirectory);
    }

    /// <summary>Folder that holds the bundled tool programs.</summary>
    public string ToolsDirectory { get; }

    public string SetupDirectory => _setupDirectory;

    public string TargetDirectory => _targetDirectory;

    public string? SetupExePath => _setupExe;

    /// <summary>
    /// Checks the setup folder and reads the archive indexes. Returns the archives that are still
    /// present, with file names, sizes and unpacked sizes when the index is readable.
    /// </summary>
    /// <exception cref="InstallException">The folder, setup.exe or the .bin archives are missing or not supported.</exception>
    public IReadOnlyList<ArchiveInfo> Plan()
    {
        Discover();
        var archives = new List<ArchiveInfo>();
        foreach (string bin in _binPaths)
        {
            if (!File.Exists(bin))
            {
                continue;
            }

            string name = Path.GetFileName(bin);
            long size = new FileInfo(bin).Length;
            try
            {
                ArchiveIndex index = FreeArcArchiveReader.ReadIndex(bin);
                archives.Add(new ArchiveInfo
                {
                    Name = name,
                    FullPath = bin,
                    SizeBytes = size,
                    Entries = index.Files,
                    TotalBytes = index.TotalBytes,
                    BlockMethods = index.BlockMethods,
                });
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                _log($"  note: {name}: index not readable ({e.Message}); extraction still works");
                archives.Add(new ArchiveInfo { Name = name, FullPath = bin, SizeBytes = size });
            }
        }

        return archives;
    }

    /// <summary>Runs the whole install. Progress and events can be raised from worker threads.</summary>
    /// <exception cref="InstallException">The setup folder does not pass the checks or free space is too low.</exception>
    public async Task<InstallResult> RunAsync(
        IProgress<InstallProgress>? progress = null,
        Action<InstallEvent>? onEvent = null,
        CancellationToken cancellationToken = default)
    {
        double lastReported = 0;
        void Report(double fraction, string status)
        {
            lastReported = Math.Clamp(fraction, 0.0, 1.0);
            progress?.Report(new InstallProgress(lastReported, status));
        }

        void Emit(InstallEvent value) => onEvent?.Invoke(value);

        IReadOnlyList<ArchiveInfo> archives = Plan();
        Directory.CreateDirectory(_targetDirectory);
        List<string> allNames = _binPaths.Select(p => Path.GetFileName(p)).ToList();

        _log($"Setup folder : {_setupDirectory}");
        _log($"Install to   : {_targetDirectory}");
        _log($"Archives     : {string.Join(", ", allNames)}");
        if (archives.Count == 0)
        {
            _log("All archives are already extracted. Nothing to do.");
            return new InstallResult(InstallOutcome.Success, "Nothing to do.", 0, 0, 0, Array.Empty<string>());
        }

        long unpackTotal = 0;
        long binTotal = 0;
        var unknown = new List<string>();
        foreach (ArchiveInfo archive in archives)
        {
            binTotal += archive.SizeBytes;
            if (archive.TotalBytes is long total)
            {
                unpackTotal += total;
            }
            else
            {
                unknown.Add(archive.Name);
            }
        }

        double totalWeight = 0;
        foreach (ArchiveInfo archive in archives)
        {
            totalWeight += WeightOf(archive);
        }

        if (totalWeight <= 0)
        {
            totalWeight = 1;
        }

        _log($"Pending      : {(unknown.Count == 0 ? HumanSize.Format(unpackTotal) : "unknown size (index unreadable)")} to unpack from {HumanSize.Format(binTotal)} of archives");
        if (unknown.Count > 0)
        {
            _log("  note: index unreadable for: " + string.Join(", ", unknown));
        }
        else
        {
            long free = GetFreeSpace(_targetDirectory);
            if (free + binTotal < unpackTotal + SafetyMarginBytes)
            {
                throw new InstallException(
                    $"Not enough free space. After deleting all archives there would be {HumanSize.Format(free + binTotal)}, " +
                    $"but the install needs {HumanSize.Format(unpackTotal)} (plus {HumanSize.Format(SafetyMarginBytes)} safety margin). " +
                    "Free some space or pick another drive.");
            }

            _log($"Free space   : {HumanSize.Format(free)} now, {HumanSize.Format(free + binTotal)} after deleting the archives, {HumanSize.Format(unpackTotal)} needed. OK.");
        }

        string workDirectory = Path.Combine(Path.GetTempPath(), "helix-" + Guid.NewGuid().ToString("N")[..8]);
        string workTmp = Path.Combine(_targetDirectory, WorkTmpFolderName);
        bool okAll = true;
        InstallOutcome outcome = InstallOutcome.Failed;
        long installedBytes = 0;
        long freedBytes = 0;
        int filesInstalled = 0;

        try
        {
            (string toolsDir, bool hasArcIni) = await PrepareToolsAsync(workDirectory, cancellationToken).ConfigureAwait(false);
            int copied = CopyAppFiles(Path.Combine(workDirectory, "setup"), _targetDirectory);
            if (copied > 0)
            {
                _log($"Copied {copied} file(s) from setup.exe into the game folder (e.g. _Redist).");
            }

            TryDeleteDirectory(workTmp);
            Directory.CreateDirectory(workTmp);
            if (ClsIniTuner.Tune(toolsDir, workTmp))
            {
                _log("Adjusted codec memory limits in CLS.ini for this PC.");
            }
            else
            {
                _log("  note: setup.exe has no CLS.ini; codec memory limits are unchanged.");
            }

            // An archive that holds codec helper programs missing from the tools folder goes first.
            string? arcIniPath = hasArcIni ? Path.Combine(toolsDir, "arc.ini") : null;
            ExtractionPlan plan = ArchiveOrder.Plan(archives, toolsDir, arcIniPath, _targetDirectory, _options.PreferredOrder);
            if (plan.MissingHelpers.Count > 0)
            {
                throw new InstallException(
                    "Missing codec helper program(s): " + string.Join(", ", plan.MissingHelpers) + ". " +
                    "This setup calls them, but they are not in the setup's tools folder and no readable archive contains them. " +
                    "The setup files may be incomplete or damaged, or an archive with an unreadable index may hold them.");
            }

            IReadOnlyList<PlannedArchive> planned = plan.Archives;
            string naturalNames = string.Join(", ", archives.Select(a => a.Name));
            string plannedNames = string.Join(", ", planned.Select(p => p.Archive.Name));
            if (!plannedNames.Equals(naturalNames, StringComparison.Ordinal))
            {
                _log($"Extraction order: {plannedNames} (chosen order; archives with codec helper tools go first).");
            }

            if (plan.NeededHelpers.Count > 0)
            {
                var helperParts = new List<string>();
                foreach (string helper in plan.NeededHelpers)
                {
                    string? holder = plan.Archives
                        .FirstOrDefault(p => p.HelperFiles.Any(f => f.Destination.Equals(helper, StringComparison.OrdinalIgnoreCase)))
                        ?.Archive.Name;
                    if (holder is null && File.Exists(Path.Combine(_targetDirectory, helper.Replace('/', Path.DirectorySeparatorChar))))
                    {
                        holder = "game folder";
                    }

                    helperParts.Add(holder is null ? helper : $"{helper} ({holder})");
                }

                _log("Codec helpers: " + string.Join(", ", helperParts) + ".");
            }

            // A helper archive may be deleted already (an earlier run unpacked it). Its helper
            // files are then in the game folder: copy them into the tools folder before unpacking.
            int earlierHelpers = CopyHelpersFoundInTarget(plan.NeededHelpers, _targetDirectory, toolsDir);
            if (earlierHelpers > 0)
            {
                _log($"  Copied {earlierHelpers} codec helper file(s) from the game folder into the tools folder (left from an earlier run).");
            }

            double baseWeight = 0;
            Md5List md5Table = LoadMd5List(_options.Verify);
            var verified = new Dictionary<string, int>();
            int totalEntries = 0;

            foreach (PlannedArchive step in planned)
            {
                ArchiveInfo archive = step.Archive;
                cancellationToken.ThrowIfCancellationRequested();
                double weight = WeightOf(archive);

                // A retry must not redo finished work: when every file of this archive is already
                // in the game folder and passes the size/MD5 check, skip the extraction.
                if (archive.Entries is not null)
                {
                    _log($"Checking {archive.Name} files ...");
                    Emit(new InstallEvent(InstallEventKind.ArchiveChecking, archive.Name, 0, baseWeight / totalWeight, $"Checking {archive.Name} ..."));
                    VerificationResult precheck = await Task.Run(
                        () => CheckArchiveFiles(
                            _targetDirectory,
                            archive,
                            md5Table,
                            _options.Verify,
                            cancellationToken,
                            (done, total) =>
                            {
                                double fileFraction = total > 0 ? (double)done / total : 1.0;
                                double overall = OverallFraction(baseWeight, weight, totalWeight, fileFraction);
                                Report(overall, string.Create(CultureInfo.InvariantCulture, $"Checking {archive.Name} ({done}/{total}) ..."));
                                Emit(new InstallEvent(InstallEventKind.ArchiveProgress, archive.Name, fileFraction, overall));
                            }),
                        cancellationToken).ConfigureAwait(false);
                    if (precheck.Missing.Count == 0 && precheck.Bad == 0)
                    {
                        baseWeight += weight;
                        string md5Skipped = md5Table.Count > 0 && _options.Verify && precheck.Ok > 0
                            ? $" ({precheck.Ok} MD5 checked)"
                            : "";
                        _log(string.Create(CultureInfo.InvariantCulture, $"  {archive.Entries.Count} file(s) already in place{md5Skipped}; skipping extraction of {archive.Name}."));
                        Report(baseWeight / totalWeight, $"{archive.Name} already in place");
                        Emit(new InstallEvent(InstallEventKind.ArchiveSkipped, archive.Name, 1, baseWeight / totalWeight, "Already in place", 0, archive.Entries.Count));
                        totalEntries += archive.Entries.Count;
                        verified[archive.Name] = precheck.Ok;

                        // Helper programs of a skipped archive are already in the game folder too.
                        int skippedHelpers = CopyHelperFiles(step.HelperFiles, _targetDirectory, toolsDir)
                            + CopyHelpersFoundInTarget(plan.NeededHelpers, _targetDirectory, toolsDir);
                        if (skippedHelpers > 0)
                        {
                            _log($"  Copied {skippedHelpers} codec helper file(s) into the tools folder.");
                        }

                        long freedSkip = TryDeleteArchive(archive);
                        installedBytes += archive.TotalBytes ?? 0;
                        freedBytes += freedSkip;
                        filesInstalled += archive.Entries.Count;
                        Emit(new InstallEvent(InstallEventKind.ArchiveDeleted, archive.Name, 1, baseWeight / totalWeight, null, freedSkip));
                        continue;
                    }
                }

                _log($"Extracting {archive.Name} ({HumanSize.Format(archive.SizeBytes)}) ...");
                Emit(new InstallEvent(InstallEventKind.ArchiveStarted, archive.Name, 0, baseWeight / totalWeight));
                var stopwatch = Stopwatch.StartNew();

                ExtractionOutcome extracted = await UnarcHost.ExtractAsync(
                    new UnarcHostRequest(Path.Combine(toolsDir, HostExeName), toolsDir, archive, _targetDirectory, workTmp, hasArcIni),
                    update =>
                    {
                        double overall = OverallFraction(baseWeight, weight, totalWeight, update.ArchiveFraction);
                        Report(overall, update.Status);
                        Emit(new InstallEvent(InstallEventKind.ArchiveProgress, archive.Name, update.ArchiveFraction, overall, update.Status));
                    },
                    cancellationToken).ConfigureAwait(false);

                if (extracted.ExitCode != 0)
                {
                    string message = $"  unarc error code {extracted.ExitCode}";
                    if (extracted.Errors.Count > 0)
                    {
                        message += ": " + string.Join(" | ", extracted.Errors.TakeLast(3));
                    }

                    _log(message);
                    _log($"{archive.Name} was NOT deleted. Fix the problem and run again to retry.");
                    Emit(new InstallEvent(InstallEventKind.ArchiveFailed, archive.Name, 0, baseWeight / totalWeight, "Extraction failed"));
                    okAll = false;
                    outcome = InstallOutcome.Failed;
                    break;
                }

                stopwatch.Stop();
                baseWeight += weight;
                Report(baseWeight / totalWeight, $"{archive.Name} done");

                // Check the files of this archive before its .bin is removed.
                if (archive.Entries is not null)
                {
                    _log($"Checking {archive.Name} files ...");
                    Emit(new InstallEvent(InstallEventKind.ArchiveChecking, archive.Name, 1, baseWeight / totalWeight, $"Checking {archive.Name} ..."));
                    VerificationResult check = await Task.Run(
                        () => CheckArchiveFiles(
                            _targetDirectory,
                            archive,
                            md5Table,
                            _options.Verify,
                            cancellationToken,
                            (done, total) =>
                            {
                                Report(baseWeight / totalWeight, string.Create(CultureInfo.InvariantCulture, $"Checking {archive.Name} ({done}/{total}) ..."));
                            }),
                        cancellationToken).ConfigureAwait(false);

                    if (check.Missing.Count > 0 || check.Bad > 0)
                    {
                        string badNames = string.Join(", ", check.Missing.Concat(check.BadNames).Take(5));
                        _log($"  check failed for {archive.Name}: {check.Missing.Count} missing, {check.Bad} bad{(badNames.Length > 0 ? ": " + badNames : "")}");
                        _log($"{archive.Name} was NOT deleted. Run again to retry.");
                        Emit(new InstallEvent(InstallEventKind.ArchiveFailed, archive.Name, 1, baseWeight / totalWeight, "File check failed"));
                        okAll = false;
                        outcome = InstallOutcome.Failed;
                        break;
                    }

                    totalEntries += archive.Entries.Count;
                    verified[archive.Name] = check.Ok;
                    string md5Text = md5Table.Count > 0 && _options.Verify
                        ? $" ({check.Ok} MD5 checked)"
                        : "";
                    _log(string.Create(CultureInfo.InvariantCulture, $"  {archive.Entries.Count} file(s) OK{md5Text} in {stopwatch.Elapsed.TotalSeconds:0} s."));
                    Emit(new InstallEvent(InstallEventKind.ArchiveCompleted, archive.Name, 1, baseWeight / totalWeight, null, 0, archive.Entries.Count));
                }
                else
                {
                    _log(string.Create(CultureInfo.InvariantCulture, $"  extracted in {stopwatch.Elapsed.TotalSeconds:0} s."));
                    Emit(new InstallEvent(InstallEventKind.ArchiveCompleted, archive.Name, 1, baseWeight / totalWeight));
                }

                // Helper programs of external codecs must sit in the tools folder for the next archives.
                int copiedHelpers = CopyHelperFiles(step.HelperFiles, _targetDirectory, toolsDir)
                    + CopyHelpersFoundInTarget(plan.NeededHelpers, _targetDirectory, toolsDir);
                if (copiedHelpers > 0)
                {
                    _log($"  Copied {copiedHelpers} codec helper file(s) into the tools folder.");
                }

                // The files are in place and checked: free this archive's space before the next one.
                long freed = TryDeleteArchive(archive);
                installedBytes += archive.TotalBytes ?? 0;
                freedBytes += freed;
                filesInstalled += archive.Entries?.Count ?? 0;
                Emit(new InstallEvent(InstallEventKind.ArchiveDeleted, archive.Name, 1, baseWeight / totalWeight, null, freed));
            }

            if (okAll)
            {
                outcome = InstallOutcome.Success;
                if (_options.KeepSetup)
                {
                    _log("Kept setup.exe (--keep-setup).");
                }
                else
                {
                    try
                    {
                        long freed = DeleteFile(_setupExe!);
                        freedBytes += freed;
                        _log($"Deleted setup.exe (freed {HumanSize.Format(freed)}).");
                        Emit(new InstallEvent(InstallEventKind.SetupDeleted, Message: "setup.exe", FreedBytes: freed));
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                    {
                        _log($"Could not delete setup.exe: {e.Message}");
                    }
                }

                _log($"Install finished: {totalEntries} file(s) from {archives.Count} archive(s) in {_targetDirectory}.");
                if (verified.Count > 0)
                {
                    bool md5Checked = _options.Verify && md5Table.Count > 0;
                    _log(md5Checked
                        ? "All extracted files are complete and match the MD5 list."
                        : "All extracted files are complete (sizes checked).");
                }

                Report(1.0, "Done");
                Emit(new InstallEvent(InstallEventKind.Completed, OverallFraction: 1, Message: "Done"));
            }
        }
        catch (OperationCanceledException)
        {
            _log("Install cancelled. The archive was kept.");
            okAll = false;
            outcome = InstallOutcome.Cancelled;
        }
        catch (InstallException e)
        {
            _log(e.Message);
            okAll = false;
            outcome = InstallOutcome.Failed;
        }
        finally
        {
            TryDeleteDirectory(workTmp);
            TryDeleteDirectory(workDirectory);
            Report(okAll ? 1.0 : lastReported, outcome == InstallOutcome.Cancelled ? "Stopped" : okAll ? "Done" : "Failed");
        }

        List<string> remaining = archives.Where(a => File.Exists(a.FullPath)).Select(a => a.Name).ToList();
        string resultMessage = outcome switch
        {
            InstallOutcome.Success => "Install finished.",
            InstallOutcome.Cancelled => "Install cancelled. The archive was kept.",
            _ => "Install did not finish.",
        };
        return new InstallResult(outcome, resultMessage, installedBytes, freedBytes, filesInstalled, remaining);
    }

    private void Discover()
    {
        if (!Directory.Exists(_setupDirectory))
        {
            throw new InstallException($"Setup folder not found: {_setupDirectory}");
        }

        _setupExe = null;
        foreach (string file in Directory.EnumerateFiles(_setupDirectory))
        {
            if (Path.GetFileName(file).Equals("setup.exe", StringComparison.OrdinalIgnoreCase))
            {
                _setupExe = file;
                break;
            }
        }

        if (_setupExe is null)
        {
            throw new InstallException($"setup.exe was not found in {_setupDirectory}");
        }

        _binPaths = Directory.EnumerateFiles(_setupDirectory)
            .Where(p => Path.GetExtension(p).Equals(".bin", StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => Path.GetFileName(p) ?? "", NaturalStringComparer.Instance)
            .ToList();
        if (_binPaths.Count == 0)
        {
            throw new InstallException($"No .bin archive files were found in {_setupDirectory}");
        }

        foreach (string bin in _binPaths)
        {
            if (!FreeArcArchiveReader.HasSignature(bin))
            {
                throw new InstallException(
                    $"{Path.GetFileName(bin)} is not a FreeArc archive. This tool works with Inno Setup + FreeArc setup folders.");
            }
        }
    }

    private async Task<(string ToolsDir, bool HasArcIni)> PrepareToolsAsync(string workDirectory, CancellationToken cancellationToken)
    {
        string setupRoot = Path.Combine(workDirectory, "setup");
        Directory.CreateDirectory(setupRoot);
        string innoExtract = Path.Combine(ToolsDirectory, InnoExtractName);
        string host = Path.Combine(ToolsDirectory, HostExeName);
        foreach (string required in new[] { innoExtract, host })
        {
            if (!File.Exists(required))
            {
                throw new InstallException($"Required tool not found: {required}. Keep the 'bin' folder next to the program.");
            }
        }

        _log("Reading installer tools from setup.exe ...");
        var startInfo = new ProcessStartInfo
        {
            FileName = innoExtract,
            WorkingDirectory = ToolsDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.ArgumentList.Add("-e");
        startInfo.ArgumentList.Add("-d");
        startInfo.ArgumentList.Add(setupRoot);
        startInfo.ArgumentList.Add("--silent");
        startInfo.ArgumentList.Add(_setupExe!);

        using Process process = Process.Start(startInfo) ?? throw new InstallException("Could not start innoextract.exe.");
        Task<string> outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        Task<string> errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await Task.WhenAll(outputTask, errorTask).ConfigureAwait(false);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            string output = (outputTask.Result + errorTask.Result).Trim();
            if (output.Length > 2000)
            {
                output = output[^2000..];
            }

            throw new InstallException("Could not read setup.exe:\n" + output);
        }

        string toolsDir = Path.Combine(setupRoot, "tmp");
        if (!File.Exists(Path.Combine(toolsDir, "unarc.dll")))
        {
            throw new InstallException("setup.exe has no unarc.dll. This is not an Inno Setup + FreeArc installer, or it uses another layout.");
        }

        // The 32-bit host must sit in the tools folder: unarc.dll finds cls-*.dll next to itself.
        File.Copy(host, Path.Combine(toolsDir, HostExeName), overwrite: true);
        bool hasArcIni = File.Exists(Path.Combine(toolsDir, "arc.ini"));
        if (!hasArcIni)
        {
            _log("  note: setup.exe has no arc.ini");
        }

        return (toolsDir, hasArcIni);
    }

    /// <summary>Checks the files of one archive in the target folder: sizes, and MD5 when enabled.</summary>
    public static VerificationResult CheckArchiveFiles(
        string targetDirectory,
        ArchiveInfo archive,
        Md5List md5Table,
        bool verify,
        CancellationToken cancellationToken = default,
        Action<int, int>? onProgress = null)
    {
        IReadOnlyList<ArchiveEntry> entries = archive.Entries ?? Array.Empty<ArchiveEntry>();
        return verify
            ? Md5Verifier.Verify(targetDirectory, entries, md5Table, cancellationToken, onProgress)
            : new VerificationResult(0, 0, Array.Empty<string>(), Md5Verifier.FindMissingOrWrongSize(targetDirectory, entries, cancellationToken, onProgress));
    }

    /// <summary>Progress weight of one archive: its unpacked size, or its archive size when the size is unknown.</summary>
    internal static double WeightOf(ArchiveInfo archive) =>
        archive.TotalBytes is long total && total > 0 ? total : Math.Max(1, archive.SizeBytes);

    /// <summary>Overall progress 0..1 from the finished archive weight and the current archive fraction.</summary>
    internal static double OverallFraction(double doneWeight, double currentWeight, double totalWeight, double archiveFraction)
    {
        if (totalWeight <= 0)
        {
            return archiveFraction >= 1.0 ? 1.0 : 0.0;
        }

        double value = (doneWeight + Math.Clamp(archiveFraction, 0.0, 1.0) * currentWeight) / totalWeight;
        return Math.Clamp(value, 0.0, 1.0);
    }

    private long TryDeleteArchive(ArchiveInfo archive)
    {
        try
        {
            long freed = DeleteFile(archive.FullPath);
            _log($"  Deleted {archive.Name} (freed {HumanSize.Format(freed)}).");
            return freed;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log($"  Could not delete {archive.Name}: {e.Message}. It stays on disk.");
            return 0;
        }
    }

    private Md5List LoadMd5List(bool verify)
    {
        if (!verify)
        {
            return Md5Verifier.LoadList(Path.Combine(_targetDirectory, "_Redist", "fitgirl.md5"));
        }

        // setup.exe copies _Redist into the game folder. Other repacks keep the list in the root.
        foreach (string candidate in new[]
        {
            Path.Combine(_targetDirectory, "_Redist", "fitgirl.md5"),
            Path.Combine(_targetDirectory, "fitgirl.md5"),
            Path.Combine(_setupDirectory, "_Redist", "fitgirl.md5"),
        })
        {
            if (File.Exists(candidate))
            {
                return Md5Verifier.LoadList(candidate);
            }
        }

        return Md5Verifier.LoadList(Path.Combine(_targetDirectory, "_Redist", "fitgirl.md5"));
    }

    private static int CopyAppFiles(string setupRoot, string targetDirectory)
    {
        // Files that setup.exe installs directly into the game folder (for example _Redist).
        string app = Path.Combine(setupRoot, "app");
        if (!Directory.Exists(app))
        {
            return 0;
        }

        int copied = 0;
        foreach (string source in Directory.EnumerateFiles(app, "*", SearchOption.AllDirectories))
        {
            string destination = Path.Combine(targetDirectory, Path.GetRelativePath(app, source));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(source, destination, overwrite: true);
            copied++;
        }

        return copied;
    }

    private static int CopyHelperFiles(IReadOnlyList<HelperFile> files, string sourceDirectory, string toolsDirectory)
    {
        int copied = 0;
        foreach (HelperFile file in files)
        {
            string source = Path.Combine(sourceDirectory, file.Source.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(source))
            {
                continue;
            }

            string destination = Path.Combine(toolsDirectory, file.Destination.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(source, destination, overwrite: true);
            copied++;
        }

        return copied;
    }

    private static int CopyHelpersFoundInTarget(IReadOnlyList<string> helpers, string targetDirectory, string toolsDirectory)
    {
        // Helpers that are already in the game folder: left by an earlier run (its helper archive
        // is deleted by now), or unpacked from an archive whose index is unreadable. Copy each
        // helper program and the files in its folder into the tools folder.
        int copied = 0;
        var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Copy(string relative)
        {
            if (!done.Add(relative))
            {
                return;
            }

            string source = Path.Combine(targetDirectory, relative.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(source))
            {
                return;
            }

            string destination = Path.Combine(toolsDirectory, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(source, destination, overwrite: true);
            copied++;
        }

        foreach (string program in helpers)
        {
            string toolsProgram = Path.Combine(toolsDirectory, program.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(toolsProgram))
            {
                continue;
            }

            string sourceProgram = Path.Combine(targetDirectory, program.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(sourceProgram))
            {
                continue;
            }

            Copy(program);
            int slash = program.LastIndexOf('/');
            if (slash < 0)
            {
                continue;
            }

            string folder = program[..(slash + 1)];
            string sourceFolder = Path.Combine(targetDirectory, folder.Replace('/', Path.DirectorySeparatorChar));
            foreach (string file in Directory.EnumerateFiles(sourceFolder, "*", SearchOption.AllDirectories))
            {
                Copy(folder + Path.GetRelativePath(sourceFolder, file).Replace('\\', '/'));
            }
        }

        return copied;
    }

    private static long GetFreeSpace(string directory)
    {
        try
        {
            string root = Path.GetPathRoot(directory) ?? directory;
            return new DriveInfo(root).AvailableFreeSpace;
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
        {
            throw new InstallException($"Cannot read the free space on the drive of {directory}: {e.Message}");
        }
    }

    private static long DeleteFile(string path)
    {
        try
        {
            long size = new FileInfo(path).Length;
            File.Delete(path);
            return size;
        }
        catch (UnauthorizedAccessException)
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                throw;
            }

            info.Attributes &= ~FileAttributes.ReadOnly;
            long size = info.Length;
            File.Delete(path);
            return size;
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
