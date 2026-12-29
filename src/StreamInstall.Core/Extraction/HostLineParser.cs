using System.Globalization;

namespace StreamInstall.Core.Extraction;

public enum HostLineKind
{
    Read,
    Write,
    File,
    Error,
    Result,
    Other,
}

/// <summary>One parsed line from unarc-host-x86.exe's stdout.</summary>
public sealed record HostLine(
    HostLineKind Kind,
    int ReadMb = 0,
    int TotalMb = 0,
    int WriteMb = 0,
    int Result = 0,
    string Text = "");

/// <summary>
/// Parses the line protocol of unarc-host-x86.exe:
/// "read &lt;mb&gt; &lt;total_mb&gt; &lt;write_mb&gt;", "write ...", "file &lt;name&gt;",
/// "error &lt;code&gt; &lt;text&gt;", "result &lt;code&gt;".
/// </summary>
public static class HostLineParser
{
    public static HostLine Parse(string line)
    {
        if (line.StartsWith("read ", StringComparison.Ordinal) || line.StartsWith("write ", StringComparison.Ordinal))
        {
            string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 4
                && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int read)
                && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int total)
                && int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int write))
            {
                return new HostLine(parts[0] == "read" ? HostLineKind.Read : HostLineKind.Write, read, total, write);
            }

            return new HostLine(HostLineKind.Other, Text: line);
        }

        if (line.StartsWith("file ", StringComparison.Ordinal))
        {
            return new HostLine(HostLineKind.File, Text: line[5..]);
        }

        if (line.StartsWith("error ", StringComparison.Ordinal))
        {
            return new HostLine(HostLineKind.Error, Text: line[6..].Trim());
        }

        if (line.StartsWith("result ", StringComparison.Ordinal))
        {
            return int.TryParse(line.AsSpan(7).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int code)
                ? new HostLine(HostLineKind.Result, Result: code)
                : new HostLine(HostLineKind.Other, Text: line);
        }

        return new HostLine(HostLineKind.Other, Text: line);
    }
}
