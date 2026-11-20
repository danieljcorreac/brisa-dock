using System.Runtime.InteropServices;

namespace Brisa.WinUI;

internal static partial class SystemStatsNativeMethods
{
    [LibraryImport("kernel32.dll")]
    internal static partial nint OpenProcess(
        uint access,
        [MarshalAs(UnmanagedType.Bool)] bool inherit,
        uint pid
    );

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CloseHandle(nint handle);

    [StructLayout(LayoutKind.Sequential)]
    internal struct Memory
    {
        public uint Length,
            Load;
        public ulong Total,
            Available,
            PageTotal,
            PageAvailable,
            VirtualTotal,
            VirtualAvailable,
            Extended;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Power
    {
        public byte AC,
            Flags,
            Percent,
            Saver;
        public uint Life,
            FullLife;
    }

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GlobalMemoryStatusEx(ref Memory memory);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetSystemPowerStatus(out Power power);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetSystemTimes(out long idle, out long kernel, out long user);
}
