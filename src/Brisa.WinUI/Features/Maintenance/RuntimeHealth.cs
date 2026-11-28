using System.Diagnostics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;

namespace Brisa.WinUI;

internal record HealthSnapshot(
    DateTimeOffset Time,
    double? CpuPercent,
    long PrivateBytes,
    long WorkingBytes,
    long ManagedBytes,
    int Handles,
    uint GdiObjects,
    uint UserObjects,
    int BackgroundJobs,
    long Ticks,
    double MeanTickMs,
    double MaxTickMs,
    int BackgroundErrors,
    IReadOnlyDictionary<string, WidgetTickSnapshot> WidgetTicks
);

internal static class RuntimeHealth
{
    static long ticks;
    static double totalMs,
        maxMs;
    static long lastCpuStamp;
    static TimeSpan lastCpu;
    static double? lastCpuPercent;

    public static void Tick(double elapsed)
    {
        ticks++;
        totalMs += elapsed;
        maxMs = Math.Max(maxMs, elapsed);
    }

    public static HealthSnapshot Capture(
        TimeProvider clock,
        int jobs,
        IReadOnlyDictionary<string, WidgetTickSnapshot> widgetTicks
    )
    {
        using var process = Process.GetCurrentProcess();
        long now = Stopwatch.GetTimestamp();
        var cpu = process.TotalProcessorTime;
        if (lastCpuStamp == 0)
        {
            lastCpuStamp = now;
            lastCpu = cpu;
        }
        else if (Stopwatch.GetElapsedTime(lastCpuStamp, now) >= TimeSpan.FromSeconds(1))
        {
            lastCpuPercent = Math.Clamp(
                (cpu - lastCpu).TotalMilliseconds
                    / Stopwatch.GetElapsedTime(lastCpuStamp, now).TotalMilliseconds
                    / Environment.ProcessorCount
                    * 100,
                0,
                100
            );
            lastCpuStamp = now;
            lastCpu = cpu;
        }
        double? percent = lastCpuPercent;
        return new(
            clock.GetUtcNow(),
            percent.HasValue ? Math.Round(percent.Value, 3) : null,
            process.PrivateMemorySize64,
            process.WorkingSet64,
            GC.GetTotalMemory(false),
            process.HandleCount,
            PInvoke.GetGuiResources(new HANDLE(process.Handle), (GET_GUI_RESOURCES_FLAGS)0),
            PInvoke.GetGuiResources(new HANDLE(process.Handle), (GET_GUI_RESOURCES_FLAGS)1),
            jobs,
            ticks,
            ticks == 0 ? 0 : totalMs / ticks,
            maxMs,
            BackgroundDiagnostics.FailureCount,
            widgetTicks
        );
    }
}
