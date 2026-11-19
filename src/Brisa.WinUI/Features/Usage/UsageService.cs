using Brisa.Core;

namespace Brisa.WinUI;

internal sealed partial class UsageService
{
    readonly IDockHost host;
    readonly string directoryPath;
    readonly Dictionary<string, UsageSnapshot> usage = [];
    readonly SemaphoreSlim usageGate = new(1, 1);
    DateTimeOffset lastAiPoll = DateTimeOffset.MinValue;
    DockSettings settings => host.Settings;

    public UsageService(IDockHost host, string directoryPath)
    {
        this.host = host;
        this.directoryPath = directoryPath;
        usage[WidgetIds.Claude] = UsageSnapshot.Empty(WidgetIds.Claude, "Conecta tu plan");
        usage[WidgetIds.Chatgpt] = UsageSnapshot.Empty(WidgetIds.Chatgpt, "Conecta tu plan");
        host.RegisterTick(Poll);
    }

    public UsageSnapshot this[string id]
    {
        get => usage[id];
        set => usage[id] = value;
    }

    public void ResetPoll() => lastAiPoll = DateTimeOffset.MinValue;

    void Poll()
    {
        if (DateTimeOffset.Now - lastAiPoll > TimeSpan.FromSeconds(5))
            host.RunBackground("usage", _ => RefreshUsageAsync());
    }
}
