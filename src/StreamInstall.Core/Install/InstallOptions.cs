namespace StreamInstall.Core.Install;

/// <summary>What to install and how.</summary>
public sealed record InstallOptions
{
    /// <summary>Folder that holds setup.exe and the .bin archives.</summary>
    public required string SetupDirectory { get; init; }

    /// <summary>Folder to install the game into.</summary>
    public required string TargetDirectory { get; init; }

    /// <summary>Keep setup.exe after a successful install.</summary>
    public bool KeepSetup { get; init; }

    /// <summary>Check unpacked files against fitgirl.md5 (when present) before an archive is deleted.</summary>
    public bool Verify { get; init; } = true;
}
