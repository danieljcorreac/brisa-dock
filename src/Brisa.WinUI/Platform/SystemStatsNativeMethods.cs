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

    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool QueryFullProcessImageName(
        nint process,
        uint flags,
        char* path,
        ref uint length
    );

    internal static unsafe string ReadProcessPath(nint process)
    {
        var buffer = new char[32768];
        uint length = (uint)buffer.Length;
        fixed (char* path = buffer)
            return QueryFullProcessImageName(process, 0, path, ref length)
                ? new string(path, 0, (int)length)
                : "";
    }

    [LibraryImport("kernel32.dll")]
    private static unsafe partial int GetApplicationUserModelId(
        nint process,
        ref uint length,
        char* id
    );

    internal static unsafe string? ReadApplicationUserModelId(nint process)
    {
        uint length = 0;
        if (GetApplicationUserModelId(process, ref length, null) != 122 || length is 0 or > 513)
            return null;
        var buffer = new char[length];
        fixed (char* id = buffer)
        {
            if (GetApplicationUserModelId(process, ref length, id) != 0)
                return null;
            int terminator = buffer.AsSpan().IndexOf('\0');
            return new string(id, 0, terminator < 0 ? buffer.Length : terminator);
        }
    }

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
