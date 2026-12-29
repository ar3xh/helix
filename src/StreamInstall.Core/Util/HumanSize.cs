using System.Globalization;

namespace StreamInstall.Core.Util;

/// <summary>Formats byte counts the same way everywhere (for example "1.8 GB").</summary>
public static class HumanSize
{
    private static readonly string[] Units = { "B", "KB", "MB", "GB", "TB" };

    public static string Format(long bytes)
    {
        double n = bytes;
        foreach (string unit in Units)
        {
            if (n < 1024 || unit == "TB")
            {
                return unit == "B"
                    ? string.Create(CultureInfo.InvariantCulture, $"{n:0} {unit}")
                    : string.Create(CultureInfo.InvariantCulture, $"{n:0.0} {unit}");
            }

            n /= 1024;
        }

        return string.Create(CultureInfo.InvariantCulture, $"{bytes} B");
    }
}
