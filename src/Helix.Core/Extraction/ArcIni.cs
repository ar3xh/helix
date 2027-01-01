using System.Text;

namespace Helix.Core.Extraction;

/// <summary>
/// Reads the external codec commands from a setup's arc.ini. Each
/// "[External compressor:name]" section names a method and its "unpackcmd" program
/// (for example "xt3azp" uses "xt3a\xtool.exe").
/// A repack can keep those helper programs inside one of the .bin archives instead of the
/// setup's tools folder, so the installer must unpack that archive first.
/// </summary>
public static class ArcIni
{
    private const string SectionPrefix = "External compressor:";

    /// <summary>
    /// Maps a method name to the helper program path (forward slashes), relative to the tools folder.
    /// Returns an empty map when arc.ini is missing.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ReadUnpackers(string? arcIniPath)
    {
        if (string.IsNullOrEmpty(arcIniPath) || !File.Exists(arcIniPath))
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        return ReadUnpackersText(File.ReadAllText(arcIniPath, Encoding.Latin1));
    }

    /// <summary>Text version of <see cref="ReadUnpackers"/>, easy to test.</summary>
    public static IReadOnlyDictionary<string, string> ReadUnpackersText(string text)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var methods = new List<string>();
        bool external = false;
        foreach (string rawLine in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                string section = line[1..^1].Trim();
                external = section.StartsWith(SectionPrefix, StringComparison.OrdinalIgnoreCase);
                methods.Clear();
                if (external)
                {
                    foreach (string name in section[SectionPrefix.Length..].Split(','))
                    {
                        string method = name.Trim();
                        if (method.Length > 0)
                        {
                            methods.Add(method);
                        }
                    }
                }

                continue;
            }

            if (!external || methods.Count == 0)
            {
                continue;
            }

            int equals = line.IndexOf('=');
            if (equals <= 0 || !line[..equals].Trim().Equals("unpackcmd", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string command = line[(equals + 1)..].Trim();
            string program = command.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
            program = program.Trim('"').Replace('\\', '/');
            if (program.Length == 0 || program.StartsWith('$') || program.StartsWith('{'))
            {
                continue;
            }

            // Some arc.ini files name the helper without its extension ("rzw d f2 f1"),
            // while the file in the tools folder is rzw.exe.
            int lastSlash = program.LastIndexOf('/');
            if (!program.AsSpan(lastSlash + 1).Contains('.'))
            {
                program += ".exe";
            }

            foreach (string method in methods)
            {
                result.TryAdd(method, program);
            }
        }

        return result;
    }
}
