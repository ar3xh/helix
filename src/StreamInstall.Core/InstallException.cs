namespace StreamInstall.Core;

/// <summary>An expected install problem with a message that can be shown to the user as is.</summary>
public sealed class InstallException : Exception
{
    public InstallException(string message) : base(message)
    {
    }

    public InstallException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
