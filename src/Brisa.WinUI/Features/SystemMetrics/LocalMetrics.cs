using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Brisa.Core;
using static Brisa.WinUI.DesktopUtilityNativeMethods;
using static Brisa.WinUI.WindowNativeMethods;

namespace Brisa.WinUI;

internal record DiskReading(string Name, long AvailableFreeSpace, long TotalSize);

/// <summary>
/// Network rates for the tile and panel. The filtered adapter list is cached and refreshed every
/// 15 seconds or when Windows reports an address or availability change; counters are read per
/// adapter, so one failing adapter does not hide the others.
/// </summary>
internal sealed class LocalMetrics
{
    static readonly TimeSpan AdapterRefresh = TimeSpan.FromSeconds(15);
    readonly TimeProvider time;
    readonly long start;
    readonly NetworkMeter network = new();
    readonly RateSmoother download = new();
    readonly RateSmoother upload = new();
    NetworkInterface[] adapters = [];
    long adaptersRead;
    volatile bool adaptersChanged = true;

    public LocalMetrics(TimeProvider time)
    {
        this.time = time;
        start = time.GetTimestamp();
        // Raised on a thread-pool thread: only mark the cached list as stale.
        NetworkChange.NetworkAddressChanged += (_, _) => adaptersChanged = true;
        NetworkChange.NetworkAvailabilityChanged += (_, _) => adaptersChanged = true;
    }

    /// <summary>Smoothed download rate in bytes per second, for display.</summary>
    public double Download => download.Shown;

    /// <summary>Smoothed upload rate in bytes per second, for display.</summary>
    public double Upload => upload.Shown;

    /// <summary>True when no connected adapter could be read.</summary>
    public bool Offline { get; private set; }

    /// <summary>Recent download rates for the sparkline.</summary>
    public NetworkGraph History { get; } = new(30);

    /// <summary>Changes with every sample, so views can skip unchanged redraws.</summary>
    public int Revision { get; private set; }

    public void ReadNetwork()
    {
        if (adaptersChanged || time.GetElapsedTime(adaptersRead) >= AdapterRefresh)
        {
            adaptersChanged = false;
            adaptersRead = time.GetTimestamp();
            try
            {
                adapters = NetworkInterface
                    .GetAllNetworkInterfaces()
                    .Where(n =>
                        n.NetworkInterfaceType
                            is not NetworkInterfaceType.Loopback
                                and not NetworkInterfaceType.Tunnel
                    )
                    .ToArray();
            }
            catch (NetworkInformationException)
            {
                adapters = [];
            }
        }
        var counters = new List<InterfaceCounters>(adapters.Length);
        foreach (var adapter in adapters)
            try
            {
                if (adapter.OperationalStatus != OperationalStatus.Up)
                    continue;
                var statistics = adapter.GetIPStatistics();
                counters.Add(new(adapter.Id, statistics.BytesReceived, statistics.BytesSent));
            }
            catch (Exception e)
                when (e is NetworkInformationException or PlatformNotSupportedException) { }
        Offline = counters.Count == 0;
        var (down, up) = network.Sample(counters, time.GetElapsedTime(start));
        download.Next(down);
        upload.Next(up);
        History.Add(down);
        Revision++;
    }

    /// <summary>
    /// Root, volume label and space of each ready drive. Blocking: call it off the UI thread.
    /// A drive that fails while being read is left out.
    /// </summary>
    public static DriveSummary[] ReadyDriveDetails()
    {
        var drives = new List<DriveSummary>();
        foreach (var drive in DriveInfo.GetDrives())
            try
            {
                if (drive.IsReady)
                    drives.Add(
                        new(
                            drive.Name,
                            drive.VolumeLabel,
                            drive.AvailableFreeSpace,
                            drive.TotalSize
                        )
                    );
            }
            catch (Exception error)
                when (error
                        is IOException
                            or UnauthorizedAccessException
                            or System.Security.SecurityException
                )
            {
                BackgroundDiagnostics.Record("drive-readiness", error);
            }
        return [.. drives];
    }

    /// <summary>Reads one drive. Blocking: call it off the UI thread.</summary>
    public static DiskReading? Drive(string? selected)
    {
        try
        {
            var drive = new DriveInfo(selected ?? Path.GetPathRoot(Environment.SystemDirectory)!);
            return drive.IsReady
                ? new(drive.Name, drive.AvailableFreeSpace, drive.TotalSize)
                : null;
        }
        catch (Exception e)
            when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}

internal static class DesktopUtilities
{
    /// <summary>Items and bytes in every drive's bin; null when Windows cannot read it. Blocking.</summary>
    public static (long Items, long Bytes)? RecycleBin()
    {
        var info = new BinInfo { Size = (uint)Marshal.SizeOf<BinInfo>() };
        return SHQueryRecycleBin(null, ref info) == 0 ? (info.Items, info.Bytes) : null;
    }

    /// <summary>
    /// Empties the bin on a short-lived STA thread, so the UI thread keeps running while Windows
    /// shows its own confirmation. Returns the HRESULT: 0 when emptied, non-zero when the user
    /// cancelled or Windows failed.
    /// </summary>
    public static Task<int> EmptyBin(nint owner)
    {
        var completion = new TaskCompletionSource<int>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var thread = new Thread(() =>
        {
            try
            {
                completion.SetResult(SHEmptyRecycleBin(owner, null, 0));
            }
            catch (Exception error)
            {
                // Deliberate catch-all: report a neutral "not emptied" instead of crashing.
                BackgroundDiagnostics.Record("recycle-bin-empty", error);
                completion.SetResult(-1);
            }
        })
        {
            IsBackground = true,
            Name = "Brisa Recycle Bin",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    public static void TimerAlert() => MessageBeep(0x40);

    /// <summary>Whether the Windows on-screen keyboard window exists.</summary>
    public static bool KeyboardOpen => FindWindow("OSKMainClass", null) != 0;

    public static void Keyboard()
    {
        var existing = FindWindow("OSKMainClass", null);
        if (existing != 0)
        {
            // The keyboard runs with UI access, so Windows usually refuses WM_CLOSE from the
            // dock; its UI Automation window pattern closes it instead.
            if (!PostMessage(existing, 0x10, 0, 0) && !WindowAutomation.Close(existing))
                throw new InvalidOperationException("The on-screen keyboard did not close.");
        }
        else
            using (
                Process.Start(
                    new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "osk.exe"))
                    {
                        UseShellExecute = true,
                    }
                )
            ) { }
    }
}
