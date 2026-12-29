using System.Globalization;
using System.Text;
using StreamInstall.Core.Platform;

namespace StreamInstall.Core.Cls;

/// <summary>
/// Lowers the memory limits that the setup's CLS.ini gives to the codec helpers (srep, lolz/magic).
///
/// The bundled CLS.ini can ask for 75% of the PC's total RAM; when other programs use memory
/// the codec cannot allocate that and extraction stops halfway with "archive data corrupted".
/// This tuner never raises a limit that the installer set, and it fills in {app} temp paths.
/// </summary>
public static class ClsIniTuner
{
    private static readonly HashSet<string> LolzSections = new(StringComparer.OrdinalIgnoreCase)
    {
        "magic", "magicl", "magic2", "magic2l", "lolly", "lollypop", "lollypop2",
    };

    /// <summary>Tunes CLS.ini in the tools folder for this PC. Returns false when there is no CLS.ini.</summary>
    public static bool Tune(string toolsDirectory, string workTmp)
    {
        string? file = FindClsIni(toolsDirectory);
        if (file is null)
        {
            return false;
        }

        (long totalMb, long availableMb) = SystemMemory.GetMemoryMb();
        string text = File.ReadAllText(file, Encoding.Latin1);
        string tuned = TuneText(text, workTmp, totalMb, availableMb);
        File.WriteAllText(file, tuned, Encoding.Latin1);
        return true;
    }

    /// <summary>Pure text version of <see cref="Tune"/>, easy to test with fixed memory values.</summary>
    public static string TuneText(string text, string workTmp, long totalPhysicalMb, long availablePhysicalMb)
    {
        long srepWant = Math.Max(512, Math.Min(2048, availablePhysicalMb / 4));
        long lolzWant = Math.Max(1024, Math.Min(4096, availablePhysicalMb / 3));

        text = text.Replace("{app}", workTmp, StringComparison.OrdinalIgnoreCase);

        var lines = new List<string>();
        var seenLolzSections = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string section = "";
        foreach (string line in SplitLines(text))
        {
            string current = line;
            string stripped = current.Trim();
            if (stripped.StartsWith('[') && stripped.EndsWith(']'))
            {
                section = stripped[1..^1].Trim();
            }
            else if (stripped.Contains('='))
            {
                int equals = current.IndexOf('=');
                string key = current[..equals].Trim();
                string value = current[(equals + 1)..];
                string sectionLower = section.ToLowerInvariant();

                if (key.Equals("MaxMemoryUsage", StringComparison.OrdinalIgnoreCase) && LolzSections.Contains(section))
                {
                    long want = WantedLolzMemory(sectionLower, lolzWant);
                    long existing = EvaluateClsSize(value, totalPhysicalMb) ?? want;
                    current = $"{key}={Math.Min(existing, want)}m";
                    seenLolzSections.Add(sectionLower);
                }
                else if (key.Equals("Memory", StringComparison.OrdinalIgnoreCase) && sectionLower == "srep")
                {
                    long existing = EvaluateClsSize(value, availablePhysicalMb) ?? srepWant;
                    current = $"{key}={Math.Min(existing, srepWant)}m";
                }
                else if (key.Equals("MaxThreadsUsage", StringComparison.OrdinalIgnoreCase) && LolzSections.Contains(section))
                {
                    // Old lolz helpers hang above 16 threads.
                    current = $"{key}=16";
                }
            }

            lines.Add(current);
        }

        // Make sure every lolz section has a memory cap.
        var final = new List<string>();
        section = "";
        foreach (string line in lines)
        {
            string stripped = line.Trim();
            final.Add(line);
            if (stripped.StartsWith('[') && stripped.EndsWith(']'))
            {
                section = stripped[1..^1].Trim().ToLowerInvariant();
                if (LolzSections.Contains(section) && !seenLolzSections.Contains(section))
                {
                    final.Add($"MaxMemoryUsage={WantedLolzMemory(section, lolzWant)}m");
                }
            }
        }

        return string.Join("\r\n", final) + "\r\n";
    }

    /// <summary>Reads a CLS.ini size like "75%-10m" or "1024m" and returns MB, or null when unreadable.</summary>
    public static long? EvaluateClsSize(string expression, long physicalMb)
    {
        string[] terms = expression.Trim().Split('-');
        long total = 0;
        for (int i = 0; i < terms.Length; i++)
        {
            string term = terms[i].Trim().ToLowerInvariant();
            int digits = 0;
            while (digits < term.Length && char.IsAsciiDigit(term[digits]))
            {
                digits++;
            }

            if (digits == 0)
            {
                return null;
            }

            long number = long.Parse(term[..digits], NumberStyles.Integer, CultureInfo.InvariantCulture);
            string unit = term[digits..].Trim();
            long megabytes = unit switch
            {
                "%" or "p" => physicalMb * number / 100,
                "" or "m" or "mb" => number,
                "g" or "gb" => number * 1024,
                "k" or "kb" => number / 1024,
                _ => -1,
            };
            if (megabytes < 0)
            {
                return null;
            }

            total += i == 0 ? megabytes : -megabytes;
        }

        return Math.Max(0, total);
    }

    private static long WantedLolzMemory(string sectionLower, long lolzWant) =>
        sectionLower.StartsWith("lollypop", StringComparison.Ordinal) ? lolzWant * 5 / 4 : lolzWant;

    private static string? FindClsIni(string toolsDirectory)
    {
        string direct = Path.Combine(toolsDirectory, "CLS.ini");
        if (File.Exists(direct))
        {
            return direct;
        }

        foreach (string candidate in Directory.EnumerateFiles(toolsDirectory))
        {
            if (Path.GetFileName(candidate).Equals("cls.ini", StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return null;
    }

    private static IEnumerable<string> SplitLines(string text)
    {
        text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        string[] parts = text.Split('\n');
        int count = parts.Length;
        if (count > 0 && parts[count - 1].Length == 0)
        {
            count--; // trailing newline is not an extra line
        }

        for (int i = 0; i < count; i++)
        {
            yield return parts[i];
        }
    }
}
