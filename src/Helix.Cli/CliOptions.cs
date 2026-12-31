namespace Helix.Cli;

/// <summary>Command line options of Helix.Cli.</summary>
internal sealed class CliOptions
{
    public string? SetupDirectory { get; private set; }

    public string? TargetDirectory { get; private set; }

    public bool KeepSetup { get; private set; }

    public bool NoVerify { get; private set; }

    public bool NoElevate { get; private set; }

    public bool Elevated { get; private set; }

    public bool DryRun { get; private set; }

    public bool ShowHelp { get; private set; }

    public bool ShowVersion { get; private set; }

    public bool ShowCheckUpdates { get; private set; }

    /// <summary>Returns null and sets <paramref name="error"/> when the arguments are wrong.</summary>
    public static CliOptions? Parse(string[] args, out string? error)
    {
        error = null;
        var options = new CliOptions();
        var positional = new List<string>();
        foreach (string arg in args)
        {
            switch (arg)
            {
                case "-h":
                case "--help":
                case "-?":
                    options.ShowHelp = true;
                    break;
                case "--version":
                    options.ShowVersion = true;
                    break;
                case "--check-updates":
                    options.ShowCheckUpdates = true;
                    break;
                case "--keep-setup":
                    options.KeepSetup = true;
                    break;
                case "--no-verify":
                    options.NoVerify = true;
                    break;
                case "--no-elevate":
                    options.NoElevate = true;
                    break;
                case "--elevated":
                    options.Elevated = true;
                    break;
                case "--dry-run":
                    options.DryRun = true;
                    break;
                default:
                    if (arg.StartsWith('-'))
                    {
                        error = "unknown option: " + arg;
                        return null;
                    }

                    positional.Add(arg);
                    break;
            }
        }

        if (options.ShowHelp || options.ShowVersion || options.ShowCheckUpdates)
        {
            return options;
        }

        if (positional.Count != 2)
        {
            error = positional.Count < 2
                ? "give the setup folder and the target folder"
                : "too many arguments";
            return null;
        }

        options.SetupDirectory = positional[0];
        options.TargetDirectory = positional[1];
        return options;
    }
}
