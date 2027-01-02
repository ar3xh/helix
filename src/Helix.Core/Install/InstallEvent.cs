namespace Helix.Core.Install;

public enum InstallEventKind
{
    ArchiveStarted,
    ArchiveChecking,
    ArchiveProgress,
    ArchiveCompleted,
    ArchiveSkipped,
    ArchiveDeleted,
    ArchiveFailed,
    SetupDeleted,
    Completed,
}

/// <summary>Structured install milestones for a user interface.</summary>
public sealed record InstallEvent(
    InstallEventKind Kind,
    string? ArchiveName = null,
    double ArchiveFraction = 0,
    double OverallFraction = 0,
    string? Message = null,
    long FreedBytes = 0,
    int FileCount = 0);
