using System.Runtime.InteropServices;
using System.Text;

namespace Brisa.WinUI;

internal static partial class DesktopWindows
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(
        nint process,
        uint flags,
        StringBuilder path,
        ref uint length
    );

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern int GetApplicationUserModelId(nint process, ref uint length, StringBuilder? id);
}
