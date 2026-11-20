using System.Runtime.InteropServices;
using System.Text;

namespace Brisa.WinUI;

internal static partial class WindowSurface
{
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);
}
