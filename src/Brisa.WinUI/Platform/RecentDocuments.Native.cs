using System.Runtime.InteropServices;
using System.Text;

namespace Brisa.WinUI;

internal static partial class RecentDocuments
{
    [DllImport("shell32.dll")]
    static extern int SHGetPropertyStoreForWindow(
        nint window,
        ref Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IProperties properties
    );

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHGetPropertyStoreFromParsingName(
        string path,
        nint context,
        uint flags,
        ref Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IProperties properties
    );
}
