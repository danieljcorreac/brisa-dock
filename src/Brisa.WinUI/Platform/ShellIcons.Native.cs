using System.Runtime.InteropServices;
using System.Text;

namespace Brisa.WinUI;

internal static partial class ShellIcons
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(
        string path,
        nint context,
        in Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IImageFactory item
    );
}
