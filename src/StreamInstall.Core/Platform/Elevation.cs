using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Text;

namespace StreamInstall.Core.Platform;

/// <summary>The user did not grant administrator rights (or the UAC prompt failed to open).</summary>
public sealed class ElevationDeniedException : Exception
{
    public ElevationDeniedException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

/// <summary>Checks for administrator rights and starts a new, elevated copy of the current app.</summary>
public static class Elevation
{
    public static bool IsAdministrator()
    {
        try
        {
            if (!OperatingSystem.IsWindows())
            {
                return true;
            }

            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch (Exception)
        {
            return true;
        }
    }

    /// <summary>
    /// Builds the file name and argument list that start the current app again.
    /// When the app runs as "dotnet StreamInstall.Cli.dll", the dll path is kept as first argument.
    /// </summary>
    public static (string FileName, List<string> Arguments) SelfLaunchCommand(IEnumerable<string> args)
    {
        var list = new List<string>();
        string? exe = Environment.ProcessPath;
        if (exe is null || Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            exe ??= "dotnet";
            string? entry = Environment.GetCommandLineArgs().FirstOrDefault();
            if (!string.IsNullOrEmpty(entry))
            {
                list.Add(entry);
            }
        }

        list.AddRange(args);
        return (exe, list);
    }

    /// <summary>Starts an elevated copy, waits for it, and returns its exit code.</summary>
    public static int RunElevatedAndWait(IEnumerable<string> args)
    {
        using Process process = StartElevated(args)
            ?? throw new ElevationDeniedException("Could not start the elevated copy of the app.");
        process.WaitForExit();
        return process.ExitCode;
    }

    /// <summary>Starts an elevated copy and returns at once. Returns false if rights were denied.</summary>
    public static bool TryStartElevated(IEnumerable<string> args)
    {
        try
        {
            using Process? process = StartElevated(args);
            return process is not null;
        }
        catch (ElevationDeniedException)
        {
            return false;
        }
    }

    /// <summary>Joins arguments into one Windows command line string.</summary>
    public static string JoinArguments(IEnumerable<string> args) => string.Join(" ", args.Select(QuoteArgument));

    /// <summary>Quotes one argument for the Windows command line parser.</summary>
    public static string QuoteArgument(string arg)
    {
        if (arg.Length > 0 && arg.All(c => !char.IsWhiteSpace(c) && c != '"'))
        {
            return arg;
        }

        var sb = new StringBuilder("\"");
        int backslashes = 0;
        foreach (char c in arg)
        {
            if (c == '\\')
            {
                backslashes++;
                continue;
            }

            if (c == '"')
            {
                sb.Append('\\', (backslashes * 2) + 1);
                sb.Append('"');
                backslashes = 0;
                continue;
            }

            if (backslashes > 0)
            {
                sb.Append('\\', backslashes);
                backslashes = 0;
            }

            sb.Append(c);
        }

        if (backslashes > 0)
        {
            sb.Append('\\', backslashes * 2);
        }

        sb.Append('"');
        return sb.ToString();
    }

    private static Process? StartElevated(IEnumerable<string> args)
    {
        (string fileName, List<string> arguments) = SelfLaunchCommand(args);
        try
        {
            return Process.Start(new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = JoinArguments(arguments),
                WorkingDirectory = AppContext.BaseDirectory,
                UseShellExecute = true,
                Verb = "runas",
            });
        }
        catch (Win32Exception e)
        {
            throw new ElevationDeniedException(
                $"Administrator rights were not granted (error {e.NativeErrorCode}). The codecs need them.", e);
        }
    }
}
