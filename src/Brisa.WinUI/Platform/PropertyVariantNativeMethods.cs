using System.Runtime.InteropServices;

namespace Brisa.WinUI;

internal static partial class PropertyVariantNativeMethods
{
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    internal struct Variant
    {
        [FieldOffset(0)]
        public ushort Type;

        [FieldOffset(8)]
        public nint Pointer;
    }

    [LibraryImport("ole32.dll")]
    internal static partial int PropVariantClear(ref Variant value);

    [LibraryImport("ole32.dll")]
    internal static partial int CoInitializeEx(nint reserved, uint flags);

    [LibraryImport("ole32.dll")]
    internal static partial void CoUninitialize();
}
