namespace StreamInstall.Core.Install;

/// <summary>Overall progress from 0 to 1, plus a short text for the status line.</summary>
public sealed record InstallProgress(double Fraction, string Status);
