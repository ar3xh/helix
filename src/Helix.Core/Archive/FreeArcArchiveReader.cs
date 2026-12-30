using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using SharpCompress.Compressors.LZMA;

namespace Helix.Core.Archive;

/// <summary>
/// Reads the file index of a FreeArc (.bin) archive without unpacking it.
/// Layout: header block, data blocks, a directory block (kind 3) and a footer block (kind 4) at the end.
/// The footer lists the control blocks; the directory block lists files, folders and sizes.
/// </summary>
public static class FreeArcArchiveReader
{
    private const int MaxTailBytes = 256 * 1024;
    private const long MaxControlCount = 100_000;
    private const long MaxEntries = 5_000_000;
    private const long MaxBlockBytes = 512L * 1024 * 1024;

    internal static ReadOnlySpan<byte> Signature => "ArC\x01"u8;

    /// <summary>True when the file starts with the FreeArc signature "ArC\x01".</summary>
    public static bool HasSignature(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            Span<byte> head = stackalloc byte[4];
            return stream.ReadAtLeast(head, 4, throwOnEndOfStream: false) == 4
                   && head.SequenceEqual(Signature);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Returns the files (not folders) and the unpacked size of a FreeArc archive.</summary>
    /// <exception cref="ArchiveFormatException">The footer or directory block is missing or invalid.</exception>
    public static ArchiveIndex ReadIndex(string path, CancellationToken cancellationToken = default)
    {
        try
        {
            return ReadIndexCore(path, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e) when (e is not ArchiveFormatException and not IOException and not UnauthorizedAccessException)
        {
            throw new ArchiveFormatException("Not a readable FreeArc archive: " + e.Message, e);
        }
    }

    private static ArchiveIndex ReadIndexCore(string path, CancellationToken cancellationToken)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024);
        long fileSize = stream.Length;

        // The footer descriptor sits at the end of the file. Find it in the last part of the file.
        int tailLength = (int)Math.Min(fileSize, MaxTailBytes);
        long tailBase = fileSize - tailLength;
        byte[] tail = new byte[tailLength];
        ReadExactly(stream, tailBase, tail);

        Footer? footer = null;
        int end = tailLength;
        while (true)
        {
            int position = LastIndexOf(tail, end, Signature);
            if (position < 0)
            {
                break;
            }

            end = position;
            if (tailBase + position + Signature.Length > fileSize)
            {
                continue;
            }

            if (!TryParseDescriptor(tail, position, out Descriptor descriptor))
            {
                continue;
            }

            if (descriptor.Kind != 4 || descriptor.Method.Length == 0)
            {
                continue;
            }

            if (tailBase + position < descriptor.CompressedSize)
            {
                continue;
            }

            footer = new Footer(descriptor, tailBase + position - descriptor.CompressedSize);
            if (tailBase + descriptor.End == fileSize)
            {
                break;
            }
        }

        if (footer is not Footer footerBlock)
        {
            throw new ArchiveFormatException("No FreeArc footer was found at the end of the file.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        byte[] footerRaw = ReadBlock(stream, footerBlock.DataPosition, footerBlock.Descriptor.CompressedSize);
        byte[] footerData = DecodeBlock(footerBlock.Descriptor.Method, footerRaw, footerBlock.Descriptor.OriginalSize, cancellationToken);

        // Footer: list of control blocks (kind, method, position relative to the footer, sizes, CRC).
        int pos = 0;
        long controlCount = ReadVarInt(footerData, ref pos);
        if (controlCount < 0 || controlCount > MaxControlCount)
        {
            throw new ArchiveFormatException("Bad footer control count.");
        }

        var controls = new List<Control>((int)controlCount);
        for (long i = 0; i < controlCount; i++)
        {
            long kind = ReadVarInt(footerData, ref pos);
            string method = ReadCString(footerData, ref pos);
            long relative = ReadVarInt(footerData, ref pos);
            long original = ReadVarInt(footerData, ref pos);
            long compressed = ReadVarInt(footerData, ref pos);
            RequireBytes(footerData, pos, 4);
            pos += 4; // CRC of this control
            controls.Add(new Control((int)kind, method, footerBlock.DataPosition - relative, original, compressed));
        }

        var entries = new List<ArchiveEntry>();
        var blockMethods = new List<string>();
        foreach (Control control in controls)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (control.Kind != 3)
            {
                continue;
            }

            if (control.Position < 0 || control.CompressedSize < 0 || control.OriginalSize < 0)
            {
                throw new ArchiveFormatException("Bad directory block position.");
            }

            byte[] raw = ReadBlock(stream, control.Position, control.CompressedSize);
            byte[] directory = DecodeBlock(control.Method, raw, control.OriginalSize, cancellationToken);
            ReadDirectoryBlock(directory, entries, blockMethods);
        }

        var files = entries.Where(e => !e.IsDirectory).ToList();
        long total = 0;
        foreach (ArchiveEntry file in files)
        {
            total = checked(total + file.Size);
        }

        return new ArchiveIndex(files, total, blockMethods);
    }

    private static void ReadDirectoryBlock(byte[] directory, List<ArchiveEntry> entries, List<string> blockMethods)
    {
        int pos = 0;
        long blockCount = ReadVarInt(directory, ref pos);
        if (blockCount < 0 || blockCount > MaxEntries)
        {
            throw new ArchiveFormatException("Bad data block count in the directory.");
        }

        var filesPerBlock = new long[blockCount];
        for (int i = 0; i < blockCount; i++)
        {
            filesPerBlock[i] = ReadVarInt(directory, ref pos);
        }

        for (int i = 0; i < blockCount; i++)
        {
            blockMethods.Add(ReadCString(directory, ref pos)); // compression method chain of each data block
        }

        for (int i = 0; i < blockCount; i++)
        {
            ReadVarInt(directory, ref pos); // data block position (relative)
        }

        for (int i = 0; i < blockCount; i++)
        {
            ReadVarInt(directory, ref pos); // compressed size
        }

        long directoryCount = ReadVarInt(directory, ref pos);
        if (directoryCount < 0 || directoryCount > MaxEntries)
        {
            throw new ArchiveFormatException("Bad folder count in the directory.");
        }

        var directories = new string[directoryCount];
        for (int i = 0; i < directoryCount; i++)
        {
            directories[i] = ReadCString(directory, ref pos);
        }

        long fileCount = 0;
        foreach (long value in filesPerBlock)
        {
            if (value < 0)
            {
                throw new ArchiveFormatException("Bad file count in the directory.");
            }

            fileCount += value;
            if (fileCount > MaxEntries)
            {
                throw new ArchiveFormatException("Too many files in the directory.");
            }
        }

        var names = new string[fileCount];
        for (int i = 0; i < fileCount; i++)
        {
            names[i] = ReadCString(directory, ref pos);
        }

        var directoryIndex = new long[fileCount];
        for (int i = 0; i < fileCount; i++)
        {
            directoryIndex[i] = ReadVarInt(directory, ref pos);
        }

        var sizes = new long[fileCount];
        for (int i = 0; i < fileCount; i++)
        {
            sizes[i] = ReadVarInt(directory, ref pos);
            if (sizes[i] < 0)
            {
                throw new ArchiveFormatException("Bad file size in the directory.");
            }
        }

        int timestampsLength = checked((int)fileCount * 4);
        RequireBytes(directory, pos, timestampsLength);
        pos += timestampsLength; // modification times

        RequireBytes(directory, pos, (int)fileCount);
        for (int i = 0; i < fileCount; i++)
        {
            bool isDirectory = directory[pos++] != 0;
            long folder = directoryIndex[i];
            string folderName = folder >= 0 && folder < directoryCount ? directories[folder] : "";
            string relative = folderName.Length == 0
                ? names[i]
                : folderName.TrimEnd('/') + "/" + names[i];
            entries.Add(new ArchiveEntry(relative.Replace('\\', '/'), sizes[i], isDirectory));
        }
    }

    /// <summary>Unpacks one control/directory block. Only the "storing" and "lzma" methods are needed for indexes.</summary>
    internal static byte[] DecodeBlock(string method, byte[] raw, long originalSize, CancellationToken cancellationToken = default)
    {
        if (originalSize < 0 || originalSize > int.MaxValue)
        {
            throw new ArchiveFormatException("Block is too large.");
        }

        int original = (int)originalSize;
        string[] chain = method.Split('+');
        if (chain.Length == 1 && chain[0] == "storing")
        {
            if (raw.Length < original)
            {
                throw new ArchiveFormatException("Stored block is shorter than expected.");
            }

            return raw.Length == original ? raw : raw.AsSpan(0, original).ToArray();
        }

        if (chain.Length == 1 && chain[0].Split(':')[0] == "lzma")
        {
            LzmaParameters parameters = ParseLzmaParameters(chain[0]);
            byte[] properties = new byte[5];
            properties[0] = (byte)(((parameters.Pb * 5) + parameters.Lp) * 9 + parameters.Lc);
            BinaryPrimitives.WriteUInt32LittleEndian(properties.AsSpan(1), parameters.DictionarySize);

            using var input = new MemoryStream(raw, writable: false);
            using LzmaStream lzma = LzmaStream.Create(properties, input, raw.Length, original, leaveOpen: false);
            byte[] output = new byte[original];
            int read = 0;
            while (read < original)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int n = lzma.Read(output, read, original - read);
                if (n <= 0)
                {
                    break;
                }

                read += n;
            }

            if (read != original)
            {
                throw new ArchiveFormatException("LZMA block is shorter than expected.");
            }

            return output;
        }

        throw new ArchiveFormatException("Unsupported control block method: " + method);
    }

    private static LzmaParameters ParseLzmaParameters(string method)
    {
        uint dictionary = 64u << 20;
        int lc = 3;
        int lp = 0;
        int pb = 2;
        string[] parts = method.Split(':');
        for (int i = 1; i < parts.Length; i++)
        {
            string parameter = parts[i];
            if (parameter.StartsWith('d'))
            {
                dictionary = (uint)Math.Clamp(ParseMemorySize(parameter[1..]), 4096, uint.MaxValue);
            }
            else if (parameter.StartsWith("lc", StringComparison.Ordinal))
            {
                lc = ParseInt(parameter[2..]);
            }
            else if (parameter.StartsWith("lp", StringComparison.Ordinal))
            {
                lp = ParseInt(parameter[2..]);
            }
            else if (parameter.StartsWith("pb", StringComparison.Ordinal))
            {
                pb = ParseInt(parameter[2..]);
            }
        }

        if (lc < 0 || lc > 8 || lp < 0 || lp > 4 || pb < 0 || pb > 4 || lc + lp > 4)
        {
            throw new ArchiveFormatException("Bad LZMA parameters in method: " + method);
        }

        return new LzmaParameters(dictionary, lc, lp, pb);
    }

    private static int ParseInt(string value) =>
        int.Parse(value.TrimStart('='), NumberStyles.Integer, CultureInfo.InvariantCulture);

    /// <summary>FreeArc memory size like "64m", "=26", "1g", "512k" or "10b" to bytes.</summary>
    private static long ParseMemorySize(string value)
    {
        string text = value.TrimStart('=');
        int digits = 0;
        while (digits < text.Length && char.IsAsciiDigit(text[digits]))
        {
            digits++;
        }

        long number = digits > 0 ? long.Parse(text[..digits], NumberStyles.Integer, CultureInfo.InvariantCulture) : 0;
        char unit = digits < text.Length ? char.ToLowerInvariant(text[digits]) : '\0';
        return unit switch
        {
            'b' => number,
            'k' => number << 10,
            'm' => number << 20,
            'g' => number << 30,
            _ => 1L << (int)Math.Clamp(number, 0, 30),
        };
    }

    private static bool TryParseDescriptor(byte[] buffer, int position, out Descriptor descriptor)
    {
        descriptor = default;
        if (position + Signature.Length > buffer.Length || !buffer.AsSpan(position, Signature.Length).SequenceEqual(Signature))
        {
            return false;
        }

        try
        {
            int pos = position + Signature.Length;
            long kind = ReadVarInt(buffer, ref pos);
            string method = ReadCString(buffer, ref pos);
            long original = ReadVarInt(buffer, ref pos);
            long compressed = ReadVarInt(buffer, ref pos);
            RequireBytes(buffer, pos, 8);
            pos += 8; // data CRC + descriptor CRC
            descriptor = new Descriptor((int)kind, method, original, compressed, pos);
            return true;
        }
        catch (ArchiveFormatException)
        {
            return false;
        }
    }

    /// <summary>FreeArc variable-length number: trailing 1 bits of the first byte give the extra length.</summary>
    internal static long ReadVarInt(byte[] buffer, ref int pos)
    {
        RequireBytes(buffer, pos, 1);
        byte first = buffer[pos];
        int ones = 0;
        byte bits = first;
        while ((bits & 1) != 0)
        {
            ones++;
            bits >>= 1;
        }

        int length = ones + 1;
        if (length == 9)
        {
            RequireBytes(buffer, pos, 9);
            ulong big = BinaryPrimitives.ReadUInt64LittleEndian(buffer.AsSpan(pos + 1));
            pos += 9;
            return unchecked((long)big);
        }

        RequireBytes(buffer, pos, length);
        ulong value = 0;
        for (int i = 0; i < length; i++)
        {
            value |= (ulong)buffer[pos + i] << (8 * i);
        }

        pos += length;
        return unchecked((long)(value >> length));
    }

    internal static string ReadCString(byte[] buffer, ref int pos)
    {
        RequireBytes(buffer, pos, 1);
        int end = Array.IndexOf(buffer, (byte)0, pos);
        if (end < 0)
        {
            throw new ArchiveFormatException("Unterminated text in archive data.");
        }

        string value = Encoding.UTF8.GetString(buffer, pos, end - pos);
        pos = end + 1;
        return value;
    }

    private static void RequireBytes(byte[] buffer, int pos, int count)
    {
        if (pos < 0 || count < 0 || pos + count > buffer.Length)
        {
            throw new ArchiveFormatException("Unexpected end of archive data.");
        }
    }

    private static byte[] ReadBlock(FileStream stream, long position, long length)
    {
        if (position < 0 || length < 0 || length > MaxBlockBytes || position + length > stream.Length)
        {
            throw new ArchiveFormatException("Block points outside the archive.");
        }

        byte[] data = new byte[(int)length];
        ReadExactly(stream, position, data);
        return data;
    }

    private static void ReadExactly(FileStream stream, long position, byte[] buffer)
    {
        stream.Seek(position, SeekOrigin.Begin);
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = stream.Read(buffer, offset, buffer.Length - offset);
            if (read <= 0)
            {
                throw new ArchiveFormatException("Unexpected end of archive.");
            }

            offset += read;
        }
    }

    private static int LastIndexOf(byte[] buffer, int endExclusive, ReadOnlySpan<byte> needle)
    {
        for (int i = endExclusive - needle.Length; i >= 0; i--)
        {
            if (buffer.AsSpan(i, needle.Length).SequenceEqual(needle))
            {
                return i;
            }
        }

        return -1;
    }

    private readonly record struct Descriptor(int Kind, string Method, long OriginalSize, long CompressedSize, int End);

    private readonly record struct Footer(Descriptor Descriptor, long DataPosition);

    private readonly record struct Control(int Kind, string Method, long Position, long OriginalSize, long CompressedSize);

    private readonly record struct LzmaParameters(uint DictionarySize, int Lc, int Lp, int Pb);
}
