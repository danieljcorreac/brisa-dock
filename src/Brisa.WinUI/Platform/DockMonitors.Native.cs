using System.Runtime.InteropServices;
using System.Text;

namespace Brisa.WinUI;

internal static partial class DockMonitors
{
    [DllImport("user32.dll")]
    static extern bool EnumDisplayMonitors(nint dc, nint rect, MonitorProc callback, nint data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool GetMonitorInfo(nint monitor, ref Info info);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplayDevices(string device, uint index, ref Device info, uint flags);

    [DllImport("user32.dll")]
    static extern nint MonitorFromPoint(ScreenPoint point, uint flags);
}
