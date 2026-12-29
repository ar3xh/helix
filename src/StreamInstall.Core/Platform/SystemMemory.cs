using System.Runtime.InteropServices;

namespace StreamInstall.Core.Platform;

/// <summary>Physical memory of this PC, used to pick codec memory limits.</summary>
public static class SystemMemory
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    /// <summary>Returns (total, available) physical memory in MB. Falls back to 4096/2048 on error.</summary>
    public static (long TotalMb, long AvailableMb) GetMemoryMb()
    {
        try
        {
            var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
            if (GlobalMemoryStatusEx(ref status))
            {
                return ((long)(status.TotalPhys / 1048576), (long)(status.AvailPhys / 1048576));
            }
        }
        catch (Exception)
        {
            // Use the fallback values below.
        }

        return (4096, 2048);
    }
}
