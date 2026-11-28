using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Brisa.WinUI;

internal static partial class WindowNativeMethods
{
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate void WinEventCallback(
        nint hook,
        uint kind,
        nint hwnd,
        int objectId,
        int childId,
        uint thread,
        uint time
    );

    [LibraryImport("user32.dll", SetLastError = true)]
    internal static partial nint SetWinEventHook(
        uint first,
        uint last,
        nint module,
        WinEventCallback callback,
        uint process,
        uint thread,
        uint flags
    );

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool UnhookWinEvent(nint hook);

    [LibraryImport(
        "user32.dll",
        EntryPoint = "FindWindowW",
        StringMarshalling = StringMarshalling.Utf16
    )]
    internal static partial nint FindWindow(string name, string? caption);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool MessageBeep(uint type);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal delegate bool MonitorProc(nint monitor, nint dc, nint rect, nint data);

    [StructLayout(LayoutKind.Sequential)]
    internal struct ScreenPoint
    {
        public int X,
            Y;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool EnumDisplayMonitors(
        nint dc,
        nint rect,
        MonitorProc callback,
        nint data
    );

    [LibraryImport("user32.dll")]
    internal static partial nint MonitorFromPoint(ScreenPoint point, uint flags);

    [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetMonitorInfo(nint monitor, ref DockMonitors.Info info);

    [LibraryImport(
        "user32.dll",
        EntryPoint = "EnumDisplayDevicesW",
        StringMarshalling = StringMarshalling.Utf16
    )]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool EnumDisplayDevices(
        string device,
        uint index,
        ref DockMonitors.Device info,
        uint flags
    );

    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW")]
    private static unsafe partial int GetClassName(nint hwnd, char* name, int capacity);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextW")]
    private static unsafe partial int GetWindowText(nint hwnd, char* title, int capacity);

    internal static unsafe string ReadWindowTitle(nint hwnd)
    {
        const int Capacity = 1024;
        char* buffer = stackalloc char[Capacity];
        int length = GetWindowText(hwnd, buffer, Capacity);
        return new string(buffer, 0, length);
    }

    internal static unsafe string ReadWindowClass(nint hwnd)
    {
        const int Capacity = 128;
        char* buffer = stackalloc char[Capacity];
        int length = GetClassName(hwnd, buffer, Capacity);
        return new string(buffer, 0, length);
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal delegate bool EnumWindow(nint hwnd, nint state);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool EnumWindows(EnumWindow callback, nint state);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool EnumChildWindows(nint parent, EnumWindow callback, nint state);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool IsWindow(nint hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool IsIconic(nint hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool ShowWindowAsync(nint hwnd, int command);

    [LibraryImport("user32.dll")]
    internal static partial uint GetDpiForWindow(nint hwnd);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetWindowPos(
        nint hwnd,
        nint insertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint flags
    );

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    internal static partial nint SetWindowLongPtr(nint hwnd, int index, nint value);

    [LibraryImport(
        "user32.dll",
        EntryPoint = "LoadImageW",
        StringMarshalling = StringMarshalling.Utf16
    )]
    internal static partial nint LoadImage(
        nint instance,
        string name,
        uint type,
        int width,
        int height,
        uint flags
    );

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool DestroyIcon(nint icon);

    [LibraryImport("user32.dll", EntryPoint = "LoadIconA")]
    internal static partial nint LoadIcon(nint instance, nint resource);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool UnregisterHotKey(nint hwnd, int id);

    [LibraryImport("user32.dll")]
    internal static partial nint CreatePopupMenu();

    [LibraryImport(
        "user32.dll",
        EntryPoint = "AppendMenuW",
        StringMarshalling = StringMarshalling.Utf16
    )]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool AppendMenu(nint menu, uint flags, nuint id, string text);

    [LibraryImport("user32.dll")]
    internal static partial uint TrackPopupMenu(
        nint menu,
        uint flags,
        int x,
        int y,
        int reserved,
        nint owner,
        nint rect
    );

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool DestroyMenu(nint menu);

    public static unsafe bool GetCursorPos(out Windows.Graphics.PointInt32 point)
    {
        System.Drawing.Point position = default;
        bool result = PInvoke.GetCursorPos(&position);
        point = new(position.X, position.Y);
        return result;
    }

    public readonly record struct WindowBounds(int Left, int Top, int Right, int Bottom);

    public static unsafe bool GetWindowRect(nint hwnd, out WindowBounds rect)
    {
        RECT bounds = default;
        bool result = PInvoke.GetWindowRect(new HWND(hwnd), &bounds);
        rect = new(bounds.left, bounds.top, bounds.right, bounds.bottom);
        return result;
    }

    public static nint GetForegroundWindow() => (nint)PInvoke.GetForegroundWindow();

    public static nint GetWindow(nint hwnd, uint command) =>
        (nint)PInvoke.GetWindow(new HWND(hwnd), (GET_WINDOW_CMD)command);

    public static nint GetWindowLongPtr(nint hwnd, int index) =>
        PInvoke.GetWindowLongPtr(new HWND(hwnd), (WINDOW_LONG_PTR_INDEX)index);

    public static bool IsWindowVisible(nint hwnd) => PInvoke.IsWindowVisible(new HWND(hwnd));

    public static bool SetForegroundWindow(nint hwnd) =>
        PInvoke.SetForegroundWindow(new HWND(hwnd));

    public static bool PostMessage(nint hwnd, uint message, nint wParam, nint lParam) =>
        PInvoke.PostMessage(new HWND(hwnd), message, new WPARAM((nuint)wParam), new LPARAM(lParam));

    public static nint SendMessage(nint hwnd, uint message, nint wParam, nint lParam) =>
        PInvoke
            .SendMessage(new HWND(hwnd), message, new WPARAM((nuint)wParam), new LPARAM(lParam))
            .Value;

    public static uint RegisterWindowMessage(string name) => PInvoke.RegisterWindowMessage(name);

    public static bool RegisterSessionNotifications(nint hwnd) =>
        PInvoke.WTSRegisterSessionNotification(new HWND(hwnd), 0);

    public static void UnregisterSessionNotifications(nint hwnd) =>
        PInvoke.WTSUnRegisterSessionNotification(new HWND(hwnd));

    public static nint DefSubclassProc(nint hwnd, uint message, nint wParam, nint lParam) =>
        PInvoke
            .DefSubclassProc(new HWND(hwnd), message, new WPARAM((nuint)wParam), new LPARAM(lParam))
            .Value;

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
