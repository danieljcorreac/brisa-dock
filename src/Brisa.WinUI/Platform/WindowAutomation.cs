using System.Runtime.InteropServices;

namespace Brisa.WinUI;

/// <summary>
/// Closes another process's window through UI Automation. Used for the on-screen keyboard,
/// which runs with UI access: Windows refuses window messages from the dock to it, while its
/// UI Automation window pattern still honours a close request.
/// </summary>
internal static class WindowAutomation
{
    const int WindowPatternId = 10009;

    [ComImport, Guid("FF48DBA4-60EF-4201-AA87-54103EEF594E")]
    class CUIAutomation { }

    [
        ComImport,
        Guid("30CBE57D-D9D0-452A-AB13-7AC5AC4825EE"),
        InterfaceType(ComInterfaceType.InterfaceIsIUnknown)
    ]
    interface IUIAutomation
    {
        // Slots before ElementFromHandle; never called.
        void CompareElements();
        void CompareRuntimeIds();
        void GetRootElement();
        IUIAutomationElement ElementFromHandle(nint window);
    }

    [
        ComImport,
        Guid("D22108AA-8AC5-49A5-837B-37BBB3D7591E"),
        InterfaceType(ComInterfaceType.InterfaceIsIUnknown)
    ]
    interface IUIAutomationElement
    {
        // Slots before GetCurrentPattern; never called.
        void SetFocus();
        void GetRuntimeId();
        void FindFirst();
        void FindAll();
        void FindFirstBuildCache();
        void FindAllBuildCache();
        void BuildUpdatedCache();
        void GetCurrentPropertyValue();
        void GetCurrentPropertyValueEx();
        void GetCachedPropertyValue();
        void GetCachedPropertyValueEx();
        void GetCurrentPatternAs();
        void GetCachedPatternAs();

        [return: MarshalAs(UnmanagedType.IUnknown)]
        object? GetCurrentPattern(int pattern);
    }

    [
        ComImport,
        Guid("0FAEF453-9208-43EF-BBB2-3B485177864F"),
        InterfaceType(ComInterfaceType.InterfaceIsIUnknown)
    ]
    interface IUIAutomationWindowPattern
    {
        void Close();
    }

    /// <summary>Asks <paramref name="window"/> to close; false when it offers no way to.</summary>
    public static bool Close(nint window)
    {
        object? automation = null,
            element = null,
            pattern = null;
        try
        {
            automation = new CUIAutomation();
            element = ((IUIAutomation)automation).ElementFromHandle(window);
            pattern = ((IUIAutomationElement)element).GetCurrentPattern(WindowPatternId);
            if (pattern is not IUIAutomationWindowPattern close)
                return false;
            close.Close();
            return true;
        }
        catch (Exception error) when (error is COMException or InvalidCastException)
        {
            BackgroundDiagnostics.Record("window-automation-close", error);
            return false;
        }
        finally
        {
            foreach (var value in new[] { pattern, element, automation })
                if (value != null && Marshal.IsComObject(value))
                    Marshal.ReleaseComObject(value);
        }
    }
}
