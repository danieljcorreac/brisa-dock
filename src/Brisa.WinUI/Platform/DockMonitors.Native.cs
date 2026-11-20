using System.Runtime.InteropServices;
using System.Text;

namespace Brisa.WinUI;

internal static partial class DockMonitors
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool GetMonitorInfo(nint monitor, ref Info info);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplayDevices(string device, uint index, ref Device info, uint flags);
}
