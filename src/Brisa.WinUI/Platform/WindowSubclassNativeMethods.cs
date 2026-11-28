using System.Runtime.InteropServices;

namespace Brisa.WinUI;

internal static partial class WindowSubclassNativeMethods
{
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate nint SubclassProc(
        nint window,
        uint message,
        nint wParam,
        nint lParam,
        nuint id,
        nint data
    );

    [LibraryImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetWindowSubclass(
        nint window,
        SubclassProc callback,
        nuint id,
        nint data
    );

    [LibraryImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool RemoveWindowSubclass(nint window, SubclassProc callback, nuint id);
}
