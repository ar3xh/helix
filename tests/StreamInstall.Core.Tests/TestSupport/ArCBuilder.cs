using System.Text;

namespace StreamInstall.Core.Tests.TestSupport;

/// <summary>
/// Builds tiny FreeArc archives with the "storing" method (no compression) so the index reader
/// can be tested without real game archives. Layout mirrors a real archive:
/// [directory block] [padding] [footer data] [footer descriptor at end of file].
/// </summary>
internal static class ArCBuilder
{
    public static byte[] BuildStoringArchive(IEnumerable<(string Path, long Size, bool IsDirectory)> entries)
    {
        List<(string Path, long Size, bool IsDirectory)> list = entries.ToList();
        byte[] header = BuildDescriptor(1, "storing", 0, 0); // header block at offset 0 carries the signature
        byte[] directoryBlock = BuildDirectoryBlock(list);
        const int padding = 16;
        int directoryOffset = header.Length;
        long footerDataPos = directoryOffset + directoryBlock.Length + padding;
        byte[] footerData = BuildFooter(footerDataPos, directoryOffset, directoryBlock.Length);

        var file = new List<byte>();
        file.AddRange(header);
        file.AddRange(directoryBlock);
        file.AddRange(new byte[padding]);
        file.AddRange(footerData);
        file.AddRange(BuildDescriptor(4, "storing", footerData.Length, footerData.Length));
        return file.ToArray();
    }

    public static byte[] BuildDescriptor(long kind, string method, long originalSize, long compressedSize)
    {
        using var stream = new MemoryStream();
        stream.Write("ArC\x01"u8);
        VarInt(stream, kind);
        CString(stream, method);
        VarInt(stream, originalSize);
        VarInt(stream, compressedSize);
        stream.Write(BitConverter.GetBytes((uint)0)); // CRC
        stream.Write(BitConverter.GetBytes((uint)0)); // descriptor CRC
        return stream.ToArray();
    }

    public static void VarInt(Stream stream, long value)
    {
        ulong v = (ulong)value;
        int ones = 0;
        while (ones < 8 && v >= (1UL << (7 * (ones + 1))))
        {
            ones++;
        }

        if (ones == 8)
        {
            stream.WriteByte(0xFF);
            for (int i = 0; i < 8; i++)
            {
                stream.WriteByte((byte)(v >> (8 * i)));
            }

            return;
        }

        int length = ones + 1;
        ulong encoded = (v << length) | ((1UL << ones) - 1);
        for (int i = 0; i < length; i++)
        {
            stream.WriteByte((byte)(encoded >> (8 * i)));
        }
    }

    private static byte[] BuildFooter(long footerDataPos, long directoryOffset, long directorySize)
    {
        using var stream = new MemoryStream();
        VarInt(stream, 1);              // one control block
        VarInt(stream, 3);              // kind 3 = directory block
        CString(stream, "storing");
        VarInt(stream, footerDataPos - directoryOffset); // position relative to the footer
        VarInt(stream, directorySize);
        VarInt(stream, directorySize);
        stream.Write(BitConverter.GetBytes((uint)0)); // CRC
        return stream.ToArray();
    }

    private static byte[] BuildDirectoryBlock(List<(string Path, long Size, bool IsDirectory)> entries)
    {
        var folders = new List<string>();
        var names = new List<string>();
        var folderIndex = new List<long>();
        foreach ((string path, long _, bool _) in entries)
        {
            string normalized = path.Replace('\\', '/');
            int slash = normalized.LastIndexOf('/');
            string folder = slash >= 0 ? normalized[..slash] : "";
            string name = slash >= 0 ? normalized[(slash + 1)..] : normalized;
            int index = folders.IndexOf(folder);
            if (index < 0)
            {
                folders.Add(folder);
                index = folders.Count - 1;
            }

            folderIndex.Add(index);
            names.Add(name);
        }

        using var stream = new MemoryStream();
        VarInt(stream, 1);                       // one data block
        VarInt(stream, entries.Count);           // files in that block
        CString(stream, "storing");              // method of the data block
        VarInt(stream, 0);                       // data block position (relative)
        VarInt(stream, 0);                       // compressed size
        VarInt(stream, folders.Count);
        foreach (string folder in folders)
        {
            CString(stream, folder);
        }

        foreach (string name in names)
        {
            CString(stream, name);
        }

        foreach (long index in folderIndex)
        {
            VarInt(stream, index);
        }

        foreach ((string _, long size, bool _) in entries)
        {
            VarInt(stream, size);
        }

        stream.Write(new byte[entries.Count * 4]); // modification times
        foreach ((string _, long _, bool isDirectory) in entries)
        {
            stream.WriteByte(isDirectory ? (byte)1 : (byte)0);
        }

        return stream.ToArray();
    }

    private static void CString(Stream stream, string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        stream.Write(bytes);
        stream.WriteByte(0);
    }
}
