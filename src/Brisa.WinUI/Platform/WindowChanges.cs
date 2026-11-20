using System.Runtime.InteropServices;

namespace Brisa.WinUI;

internal sealed partial class WindowChanges : IDisposable
{
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate void Callback(
        nint hook,
        uint kind,
        nint hwnd,
        int objectId,
        int childId,
        uint thread,
        uint time
    );

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint SetWinEventHook(
        uint first,
        uint last,
        nint module,
        Callback callback,
        uint process,
        uint thread,
        uint flags
    );

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWinEvent(nint hook);

    readonly Callback callback;
    readonly nint[] hooks;

    public WindowChanges(Action<uint, nint> changed, uint process = 0)
    {
        callback = (_, kind, hwnd, objectId, childId, _, _) =>
        {
            if (hwnd != 0 && objectId == 0 && childId == 0)
            {
                try
                {
                    changed(kind, hwnd);
                }
                catch (Exception error) when (Brisa.Core.UiFailureBudget.IsRecoverable(error))
                {
                    BackgroundDiagnostics.Record("window-events-callback", error);
                }
            }
        };
        uint flags = process == 0 ? 2u : 0u; // Out-of-context delivery; skip our own dock windows.
        hooks =
        [
            SetWinEventHook(3, 3, 0, callback, process, 0, flags),
            SetWinEventHook(0x8001, 0x8003, 0, callback, process, 0, flags),
            SetWinEventHook(0x800C, 0x800C, 0, callback, process, 0, flags),
        ];
    }

    public bool Active => hooks.All(hook => hook != 0);

    public void Dispose()
    {
        for (int i = 0; i < hooks.Length; i++)
        {
            if (hooks[i] != 0 && !UnhookWinEvent(hooks[i]))
                BackgroundDiagnostics.Record(
                    "window-events-unhook",
                    new System.ComponentModel.Win32Exception()
                );
            hooks[i] = 0;
        }
    }
}
