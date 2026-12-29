using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using StreamInstall.Core.Archive;
using StreamInstall.Core.Util;

namespace StreamInstall.Core.Extraction;

/// <summary>Everything the 32-bit host needs to unpack one archive.</summary>
public sealed record UnarcHostRequest(
    string HostExePath,
    string ToolsDirectory,
    ArchiveInfo Archive,
    string TargetDirectory,
    string WorkTmpDirectory,
    bool HasArcIni);

/// <summary>Progress inside one archive (0..1) and a text for the status line.</summary>
public sealed record ExtractionUpdate(double ArchiveFraction, string Status);

public sealed class ExtractionOutcome
{
    public int ExitCode { get; init; }

    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Runs unarc-host-x86.exe, which loads the setup's own unarc.dll and unpacks one .bin archive.
/// The host prints its progress on stdout; this class turns those lines into progress updates,
/// detects stalls and stops the host process tree when the user cancels.
/// </summary>
public static class UnarcHost
{
    public const int StallSeconds = 900;

    /// <summary>Fraction of the archive that is done, from the host's read/write MiB counters.</summary>
    public static double ComputeArchiveFraction(long? totalBytes, int readMb, int totalMb, int writeMb)
    {
        if (totalBytes is not long total || total <= 0)
        {
            return 0;
        }

        double expectedMb = Math.Max(1.0, total / 1048576.0);
        double fraction = writeMb >= 0 ? writeMb / expectedMb : 0.0;
        if (fraction > 1.0)
        {
            fraction = 1.0;
        }

        if (fraction < 0.01 && totalMb > 0 && readMb >= 0)
        {
            fraction = Math.Min(0.01, (double)readMb / Math.Max(1, totalMb) * 0.05);
        }

        return fraction;
    }

    public static Task<ExtractionOutcome> ExtractAsync(
        UnarcHostRequest request,
        Action<ExtractionUpdate>? onProgress,
        CancellationToken cancellationToken) =>
        ExtractAsync(request, onProgress, TimeSpan.FromSeconds(StallSeconds), cancellationToken);

    internal static Task<ExtractionOutcome> ExtractAsync(
        UnarcHostRequest request,
        Action<ExtractionUpdate>? onProgress,
        TimeSpan stallTimeout,
        CancellationToken cancellationToken) =>
        Task.Run(() => ExtractCore(request, onProgress, stallTimeout, cancellationToken), cancellationToken);

    private static ExtractionOutcome ExtractCore(
        UnarcHostRequest request,
        Action<ExtractionUpdate>? onProgress,
        TimeSpan stallTimeout,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = request.HostExePath,
            WorkingDirectory = request.ToolsDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = false,
        };
        startInfo.ArgumentList.Add(request.ToolsDirectory);
        startInfo.ArgumentList.Add("x");
        startInfo.ArgumentList.Add(request.Archive.FullPath);
        startInfo.ArgumentList.Add("-o+");
        if (request.HasArcIni)
        {
            startInfo.ArgumentList.Add("-cfg" + Path.Combine(request.ToolsDirectory, "arc.ini"));
        }

        startInfo.ArgumentList.Add("-dp" + request.TargetDirectory);
        startInfo.ArgumentList.Add("-w" + request.WorkTmpDirectory);

        using var process = new Process { StartInfo = startInfo };
        var gate = new object();
        var errors = new List<string>();
        bool gotResult = false;
        int resultCode = -1;
        int read = -1;
        int total = -1;
        int write = -1;
        long lastProgress = Environment.TickCount64;

        void HandleLine(string line)
        {
            HostLine parsed = HostLineParser.Parse(line);
            ExtractionUpdate? update = null;
            lock (gate)
            {
                switch (parsed.Kind)
                {
                    case HostLineKind.Result:
                        resultCode = parsed.Result;
                        gotResult = true;
                        break;
                    case HostLineKind.Read:
                    case HostLineKind.Write:
                        read = parsed.ReadMb;
                        total = parsed.TotalMb;
                        write = parsed.WriteMb;
                        lastProgress = Environment.TickCount64;
                        double fraction = ComputeArchiveFraction(request.Archive.TotalBytes, read, total, write);
                        string status = request.Archive.TotalBytes is long archiveTotal
                            ? string.Create(CultureInfo.InvariantCulture, $"{request.Archive.Name}  {HumanSize.Format((long)(fraction * archiveTotal))} / {HumanSize.Format(archiveTotal)}")
                            : string.Create(CultureInfo.InvariantCulture, $"{request.Archive.Name}  {Math.Max(0, read)} MB read");
                        update = new ExtractionUpdate(fraction, status);
                        break;
                    case HostLineKind.File:
                        lastProgress = Environment.TickCount64;
                        break;
                    case HostLineKind.Error:
                        errors.Add(parsed.Text);
                        break;
                }
            }

            if (update is not null)
            {
                onProgress?.Invoke(update);
            }
        }

        if (!process.Start())
        {
            throw new InstallException("Could not start the extraction host: " + request.HostExePath);
        }

        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                HandleLine(e.Data);
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
            {
                lock (gate)
                {
                    errors.Add(e.Data.Trim());
                }
            }
        };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        while (!process.WaitForExit(250))
        {
            if (cancellationToken.IsCancellationRequested)
            {
                KillTree(process);
                cancellationToken.ThrowIfCancellationRequested();
            }

            long idleMs;
            lock (gate)
            {
                idleMs = Environment.TickCount64 - lastProgress;
            }

            if (idleMs > stallTimeout.TotalMilliseconds)
            {
                KillTree(process);
                int minutes = Math.Max(1, (int)stallTimeout.TotalMinutes);
                throw new InstallException(
                    $"{request.Archive.Name}: no progress for {minutes} minutes; stopped. The archive was kept.");
            }
        }

        process.WaitForExit(); // let the async output readers deliver the last lines

        lock (gate)
        {
            int exitCode = gotResult ? resultCode : process.ExitCode;
            return new ExtractionOutcome { ExitCode = exitCode, Errors = errors.ToList() };
        }
    }

    private static void KillTree(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(10_000);
            }
        }
        catch (InvalidOperationException)
        {
        }
        catch (Win32Exception)
        {
        }
    }
}
