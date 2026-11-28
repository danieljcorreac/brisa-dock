using System.Runtime.InteropServices;

namespace Brisa.WinUI;

internal static partial class IconBitmapNativeMethods
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Bitmap
    {
        public int Type,
            Width,
            Height,
            WidthBytes;
        public ushort Planes,
            BitsPixel;
        public nint Bits;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct BitmapInfo
    {
        public uint Size;
        public int Width,
            Height;
        public ushort Planes,
            Bits;
        public uint Compression,
            ImageSize;
        public int X,
            Y;
        public uint Used,
            Important;
    }

    [LibraryImport("gdi32.dll")]
    internal static partial int GetObjectW(nint handle, int size, out Bitmap bitmap);

    [LibraryImport("gdi32.dll")]
    internal static partial nint CreateCompatibleDC(nint dc);

    [LibraryImport("gdi32.dll")]
    private static unsafe partial int GetDIBits(
        nint dc,
        nint bitmap,
        uint start,
        uint lines,
        byte* pixels,
        ref BitmapInfo info,
        uint usage
    );

    internal static unsafe int GetDIBits(
        nint dc,
        nint bitmap,
        uint start,
        uint lines,
        byte[] pixels,
        ref BitmapInfo info,
        uint usage
    )
    {
        fixed (byte* buffer = pixels)
            return GetDIBits(dc, bitmap, start, lines, buffer, ref info, usage);
    }

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool DeleteObject(nint handle);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool DeleteDC(nint dc);
}
