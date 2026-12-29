namespace StreamInstall.Core.Install;

public enum InstallOutcome
{
    Success,
    Failed,
    Cancelled,
}

/// <summary>Final state of one install run.</summary>
public sealed record InstallResult(
    InstallOutcome Outcome,
    string Message,
    long InstalledBytes,
    long FreedBytes,
    int FilesInstalled,
    IReadOnlyList<string> RemainingArchives);
