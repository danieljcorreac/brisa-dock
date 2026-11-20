using System.Runtime.InteropServices;

namespace Brisa.WinUI;

internal static partial class DesktopUtilityNativeMethods
{
    // Keep runtime COM marshaling for the existing interface projections.
    [DllImport("shell32.dll")]
    internal static extern int SHGetPropertyStoreForWindow(
        nint window,
        ref Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out RecentDocuments.IProperties properties
    );

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    internal static extern int SHGetPropertyStoreFromParsingName(
        string path,
        nint context,
        uint flags,
        ref Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out RecentDocuments.IProperties properties
    );

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    internal static extern void SHCreateItemFromParsingName(
        string path,
        nint context,
        in Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out ShellIcons.IImageFactory item
    );

    [LibraryImport("shell32.dll")]
    internal static partial nuint SHAppBarMessage(uint message, ref DesktopReservation.Data data);

    [LibraryImport("shell32.dll", EntryPoint = "Shell_NotifyIconW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool Shell_NotifyIcon(
        uint message,
        ref WindowsIntegration.NotifyData data
    );

    [LibraryImport("shell32.dll")]
    internal static partial int Shell_NotifyIconGetRect(
        ref WindowsIntegration.IconIdentifier identifier,
        out WindowsIntegration.Rect rectangle
    );

    [StructLayout(LayoutKind.Sequential)]
    internal struct BinInfo
    {
        public uint Size;
        public long Bytes,
            Items;
    }

    [LibraryImport(
        "shell32.dll",
        EntryPoint = "SHQueryRecycleBinW",
        StringMarshalling = StringMarshalling.Utf16
    )]
    internal static partial int SHQueryRecycleBin(string? root, ref BinInfo info);

    [LibraryImport(
        "shell32.dll",
        EntryPoint = "SHEmptyRecycleBinW",
        StringMarshalling = StringMarshalling.Utf16
    )]
    internal static partial int SHEmptyRecycleBin(nint hwnd, string? root, uint flags);

    [LibraryImport(
        "user32.dll",
        EntryPoint = "FindWindowW",
        StringMarshalling = StringMarshalling.Utf16
    )]
    internal static partial nint FindWindow(string name, string? caption);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool MessageBeep(uint type);
}
