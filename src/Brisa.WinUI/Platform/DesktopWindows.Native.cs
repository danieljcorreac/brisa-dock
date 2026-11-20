using System.Runtime.InteropServices;
using System.Text;

namespace Brisa.WinUI;

internal static partial class DesktopWindows
{
    [DllImport("user32.dll")]
    static extern bool EnumWindows(EnumWindow callback, nint state);

    [DllImport("user32.dll")]
    static extern bool EnumChildWindows(nint parent, EnumWindow callback, nint state);

    [DllImport("user32.dll")]
    static extern bool IsWindow(nint hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetWindowText(nint hwnd, StringBuilder text, int count);

    [DllImport("user32.dll")]
    static extern bool IsIconic(nint hwnd);

    [DllImport("user32.dll")]
    static extern bool ShowWindowAsync(nint hwnd, int command);

    [DllImport("kernel32.dll")]
    static extern nint OpenProcess(uint access, bool inherit, uint pid);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(
        nint process,
        uint flags,
        StringBuilder path,
        ref uint length
    );

    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(nint handle);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern int GetApplicationUserModelId(nint process, ref uint length, StringBuilder? id);
}
