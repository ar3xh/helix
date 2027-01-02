namespace Helix.App;

/// <summary>
/// Window arguments: [--setup &lt;dir&gt;] [--target &lt;dir&gt;] [--keep-setup] [--no-verify] [--no-elevate]
/// [--elevated] [--order name1,name2,...]. Two plain folder arguments work too.
/// </summary>
public sealed record AppArguments
{
    public string? Setup { get; init; }

    public string? Target { get; init; }

    public bool KeepSetup { get; init; }

    public bool Verify { get; init; } = true;

    public bool NoElevate { get; init; }

    public bool Elevated { get; init; }

    /// <summary>Archive names in the chosen extraction order. Empty keeps the natural order.</summary>
    public IReadOnlyList<string> Order { get; init; } = Array.Empty<string>();

    public static AppArguments Parse(string[] args)
    {
        string? setup = null;
        string? target = null;
        bool keepSetup = false;
        bool verify = true;
        bool noElevate = false;
        bool elevated = false;
        var order = new List<string>();
        var positional = new List<string>();

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--setup" when i + 1 < args.Length:
                    setup = args[++i];
                    break;
                case "--target" when i + 1 < args.Length:
                    target = args[++i];
                    break;
                case "--keep-setup":
                    keepSetup = true;
                    break;
                case "--no-verify":
                    verify = false;
                    break;
                case "--no-elevate":
                    noElevate = true;
                    break;
                case "--elevated":
                    elevated = true;
                    break;
                case "--order" when i + 1 < args.Length:
                    order.AddRange(args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
                    break;
                default:
                    if (!args[i].StartsWith('-'))
                    {
                        positional.Add(args[i]);
                    }

                    break;
            }
        }

        if (setup is null && positional.Count > 0)
        {
            setup = positional[0];
        }

        if (target is null && positional.Count > 1)
        {
            target = positional[1];
        }

        return new AppArguments
        {
            Setup = setup,
            Target = target,
            KeepSetup = keepSetup,
            Verify = verify,
            NoElevate = noElevate,
            Elevated = elevated,
            Order = order,
        };
    }
}
