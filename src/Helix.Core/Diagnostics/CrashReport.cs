namespace Helix.Core.Diagnostics;

/// <summary>Builds a GitHub issue link with the error details for the crash report prompt.</summary>
public static class CrashReport
{
    public const string NewIssueUrl = "https://github.com/ar3xh/helix/issues/new";
    public const int MaxBodyLength = 4000;

    /// <summary>
    /// Returns a new-issue link with the Helix version and the error text in the title and body.
    /// The user still sees the form on GitHub and decides whether to submit it.
    /// </summary>
    public static string BuildIssueUrl(string version, Exception exception)
    {
        string summary = exception.GetType().Name + ": " + exception.Message;
        if (summary.Length > 80)
        {
            summary = summary[..77] + "...";
        }

        string body = "Helix " + version + Environment.NewLine
            + Environment.NewLine
            + "What I did:" + Environment.NewLine
            + Environment.NewLine
            + "Error:" + Environment.NewLine
            + exception;
        if (body.Length > MaxBodyLength)
        {
            body = body[..MaxBodyLength] + Environment.NewLine + "...";
        }

        return NewIssueUrl
            + "?title=" + Uri.EscapeDataString("Error: " + summary)
            + "&body=" + Uri.EscapeDataString(body);
    }
}
