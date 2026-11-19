using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Brisa.WinUI;

internal static class WindowNativeMethods
{
    public static nint GetForegroundWindow() => (nint)PInvoke.GetForegroundWindow();

    public static nint GetWindow(nint hwnd, uint command) =>
        (nint)PInvoke.GetWindow(new HWND(hwnd), (GET_WINDOW_CMD)command);

    public static nint GetWindowLongPtr(nint hwnd, int index) =>
        PInvoke.GetWindowLongPtr(new HWND(hwnd), (WINDOW_LONG_PTR_INDEX)index);

    public static bool IsWindowVisible(nint hwnd) => PInvoke.IsWindowVisible(new HWND(hwnd));

    public static bool SetForegroundWindow(nint hwnd) =>
        PInvoke.SetForegroundWindow(new HWND(hwnd));

    public static unsafe uint GetWindowThreadProcessId(nint hwnd, out uint pid)
    {
        uint id = 0;
        uint thread = PInvoke.GetWindowThreadProcessId(new HWND(hwnd), &id);
        pid = id;
        return thread;
    }

    public static unsafe int DwmGetWindowAttribute(
        nint hwnd,
        int attribute,
        out int value,
        int size
    )
    {
        int data = 0;
        int result = PInvoke
            .DwmGetWindowAttribute(
                new HWND(hwnd),
                (Windows.Win32.Graphics.Dwm.DWMWINDOWATTRIBUTE)attribute,
                &data,
                (uint)size
            )
            .Value;
        value = data;
        return result;
    }
}
