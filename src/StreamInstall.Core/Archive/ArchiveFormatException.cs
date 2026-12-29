namespace StreamInstall.Core.Archive;

/// <summary>The file is not a FreeArc archive, or its index uses a layout this reader does not know.</summary>
public sealed class ArchiveFormatException : Exception
{
    public ArchiveFormatException(string message) : base(message)
    {
    }

    public ArchiveFormatException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
