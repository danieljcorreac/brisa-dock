using System.Runtime.InteropServices;

namespace Brisa.WinUI;

internal static partial class ThumbnailNativeMethods
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Margins
    {
        public int Left,
            Right,
            Top,
            Bottom;
    }

    [LibraryImport("dwmapi.dll")]
    internal static partial int DwmSetWindowAttribute(
        nint hwnd,
        int attribute,
        ref uint value,
        int size
    );

    [LibraryImport("dwmapi.dll")]
    internal static partial int DwmExtendFrameIntoClientArea(nint hwnd, ref Margins margins);

    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect
    {
        public int Left,
            Top,
            Right,
            Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Size
    {
        public int Width,
            Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Properties
    {
        public uint Flags;
        public Rect Destination,
            Source;
        public byte Opacity;

        public int Visible;
        public int ClientOnly;
    }

    [LibraryImport("dwmapi.dll")]
    internal static partial int DwmRegisterThumbnail(
        nint destination,
        nint source,
        out nint thumbnail
    );

    [LibraryImport("dwmapi.dll")]
    internal static partial int DwmUnregisterThumbnail(nint thumbnail);

    [LibraryImport("dwmapi.dll")]
    internal static partial int DwmQueryThumbnailSourceSize(nint thumbnail, out Size size);

    [LibraryImport("dwmapi.dll")]
    internal static partial int DwmUpdateThumbnailProperties(
        nint thumbnail,
        ref Properties properties
    );
}
