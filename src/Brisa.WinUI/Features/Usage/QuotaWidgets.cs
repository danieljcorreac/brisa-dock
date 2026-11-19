using Brisa.Core;
using Microsoft.UI.Xaml;

namespace Brisa.WinUI;

internal abstract class ProviderQuotaWidget(UsageService usage, string id) : UpdatingWidget(id)
{
    protected override (FrameworkElement, Action?) CreateTile(Action openPanel) =>
        usage.BuildUsageTile(Id, openPanel);

    public override void OpenPanel() => usage.ShowUsage(Id);
}

internal sealed class ClaudeQuotaWidget(UsageService usage)
    : ProviderQuotaWidget(usage, WidgetIds.Claude);

internal sealed class CodexQuotaWidget(UsageService usage)
    : ProviderQuotaWidget(usage, WidgetIds.Chatgpt);

internal sealed class AggregateQuotaWidget(UsageService usage) : UpdatingWidget(WidgetIds.AiLimits)
{
    protected override (FrameworkElement, Action?) CreateTile(Action openPanel) =>
        usage.BuildAggregateUsageTile(openPanel);

    public override void OpenPanel() => usage.ShowAggregateUsage();
}
