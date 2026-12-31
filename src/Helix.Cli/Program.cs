using System.Globalization;
using System.Text;
using Helix.Core;
using Helix.Core.Install;
using Helix.Core.Platform;
using Helix.Core.Updates;
using Helix.Core.Util;

namespace Helix.Cli;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
        }
        catch (IOException)
        {
            // Keep the default encoding when the console does not allow it.
        }

        CliOptions? options = CliOptions.Parse(args, out string? error);
        if (options is null)
        {
            Console.Error.WriteLine("error: " + error);
            PrintUsage(Console.Error);
            return 2;
        }

        if (options.ShowHelp)
        {
            PrintUsage(Console.Out);
            return 0;
        }

        if (options.ShowVersion)
        {
            Console.WriteLine("Helix " + VersionText());
            return 0;
        }

        if (options.ShowCheckUpdates)
        {
            return await CheckUpdatesAsync();
        }

        // The codecs create Global\ shared memory, so extraction needs administrator rights.
        if (!options.DryRun && !options.NoElevate && !options.Elevated && !Elevation.IsAdministrator())
        {
            Console.WriteLine("Asking for administrator rights (codecs need them)...");
            try
            {
                return Elevation.RunElevatedAndWait(args.Append("--elevated"));
            }
            catch (ElevationDeniedException e)
            {
                Console.Error.WriteLine("ERROR: " + e.Message);
                return 1;
            }
        }

        var reporter = new ConsoleReporter();
        var installer = new Installer(
            new InstallOptions
            {
                SetupDirectory = options.SetupDirectory!,
                TargetDirectory = options.TargetDirectory!,
                KeepSetup = options.KeepSetup,
                Verify = !options.NoVerify,
            },
            log: reporter.Log);

        if (options.DryRun)
        {
            return PrintPlan(installer, reporter);
        }

        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cancellation.Cancel();
        };

        try
        {
            var progress = new SyncProgress<InstallProgress>(p => reporter.Progress(p.Fraction, p.Status));
            InstallResult result = await installer.RunAsync(progress, onEvent: null, cancellation.Token);
            reporter.Finish();
            return result.Outcome switch
            {
                InstallOutcome.Success => 0,
                InstallOutcome.Cancelled => 130,
                _ => 1,
            };
        }
        catch (InstallException e)
        {
            reporter.Finish();
            Console.Error.WriteLine("ERROR: " + e.Message);
            return 1;
        }
    }

    private static int PrintPlan(Installer installer, ConsoleReporter reporter)
    {
        try
        {
            IReadOnlyList<Helix.Core.Archive.ArchiveInfo> archives = installer.Plan();
            reporter.Finish();
            Console.WriteLine("Setup folder : " + installer.SetupDirectory);
            Console.WriteLine("Install to   : " + installer.TargetDirectory);
            long total = 0;
            foreach (Helix.Core.Archive.ArchiveInfo archive in archives)
            {
                string count = archive.Entries is null
                    ? "?"
                    : archive.Entries.Count.ToString(CultureInfo.InvariantCulture);
                string unpacked = archive.TotalBytes is long bytes ? HumanSize.Format(bytes) : "?";
                Console.WriteLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"  {archive.Name,-12} {HumanSize.Format(archive.SizeBytes),10}  ->  {unpacked,-10}  ({count} files)"));
                total += archive.TotalBytes ?? 0;
            }

            Console.WriteLine("Total to unpack: " + HumanSize.Format(total));
            Console.WriteLine("Each archive is deleted right after its files are installed and checked.");
            return 0;
        }
        catch (InstallException e)
        {
            reporter.Finish();
            Console.Error.WriteLine("ERROR: " + e.Message);
            return 1;
        }
    }

    private static string VersionText() =>
        typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    private static async Task<int> CheckUpdatesAsync()
    {
        Version version = typeof(Program).Assembly.GetName().Version ?? new Version(1, 0, 0);
        UpdateCheckResult result = await UpdateChecker.CheckDetailedAsync(version);
        if (result.Failed)
        {
            Console.Error.WriteLine("error: could not check for updates (no answer from GitHub)");
            return 1;
        }

        if (result.Update is null)
        {
            Console.WriteLine("Helix " + VersionText() + " is the latest version.");
            return 0;
        }

        UpdateInfo info = result.Update;
        Console.WriteLine("Update available: Helix " + info.Version.ToString(3) + " (you have " + VersionText() + ").");
        Console.WriteLine(info.ReleaseUrl);
        if (info.SetupUrl is not null)
        {
            Console.WriteLine(info.SetupUrl);
        }

        return 0;
    }

    private static void PrintUsage(TextWriter writer)
    {
        writer.WriteLine("Helix - install an Inno Setup + FreeArc game setup and delete each .bin archive");
        writer.WriteLine("right after its files are installed and checked, so the setup files need little extra space.");
        writer.WriteLine();
        writer.WriteLine("Usage:");
        writer.WriteLine("  Helix.Cli <setup-folder> <target-folder> [options]");
        writer.WriteLine();
        writer.WriteLine("Options:");
        writer.WriteLine("  --keep-setup    Keep setup.exe after the install.");
        writer.WriteLine("  --no-verify     Skip the MD5 check of unpacked files.");
        writer.WriteLine("  --no-elevate    Do not ask for administrator rights.");
        writer.WriteLine("  --dry-run       Show the install plan and exit.");
        writer.WriteLine("  --check-updates Ask GitHub for a newer Helix release and exit.");
        writer.WriteLine("  -h, --help      Show this help.");
        writer.WriteLine("  --version       Show the version.");
        writer.WriteLine();
        writer.WriteLine("The codecs need administrator rights; the tool asks for them with a UAC prompt.");
    }
}
