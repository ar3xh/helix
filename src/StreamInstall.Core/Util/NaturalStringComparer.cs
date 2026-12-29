namespace StreamInstall.Core.Util;

/// <summary>Sorts "2.bin" before "10.bin" (numbers are compared by value, not as text).</summary>
public sealed class NaturalStringComparer : IComparer<string>
{
    public static readonly NaturalStringComparer Instance = new();

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        int i = 0;
        int j = 0;
        while (i < x.Length && j < y.Length)
        {
            if (char.IsAsciiDigit(x[i]) && char.IsAsciiDigit(y[j]))
            {
                int startI = i;
                int startJ = j;
                while (i < x.Length && char.IsAsciiDigit(x[i]))
                {
                    i++;
                }

                while (j < y.Length && char.IsAsciiDigit(y[j]))
                {
                    j++;
                }

                ReadOnlySpan<char> numberI = x.AsSpan(startI, i - startI).TrimStart('0');
                ReadOnlySpan<char> numberJ = y.AsSpan(startJ, j - startJ).TrimStart('0');
                if (numberI.Length != numberJ.Length)
                {
                    return numberI.Length - numberJ.Length;
                }

                int numberCompare = numberI.SequenceCompareTo(numberJ);
                if (numberCompare != 0)
                {
                    return numberCompare;
                }
            }
            else
            {
                char cx = char.ToLowerInvariant(x[i]);
                char cy = char.ToLowerInvariant(y[j]);
                if (cx != cy)
                {
                    return cx.CompareTo(cy);
                }

                i++;
                j++;
            }
        }

        return (x.Length - i) - (y.Length - j);
    }
}
