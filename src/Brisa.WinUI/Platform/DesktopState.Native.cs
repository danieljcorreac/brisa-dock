using System.Runtime.InteropServices;
using System.Text;

namespace Brisa.WinUI;

internal static partial class DesktopState
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(nint hwnd, StringBuilder name, int max);
}
