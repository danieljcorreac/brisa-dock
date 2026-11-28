using Brisa.Core;

namespace Brisa.WinUI;

internal sealed class UsageModule(UsageService usage) : IWidgetModule
{
    public void Register(WidgetRegistry registry)
    {
        registry.Add(UsageWidgets.Claude, _ => new ClaudeQuotaWidget(usage));
        registry.Add(UsageWidgets.Chatgpt, _ => new CodexQuotaWidget(usage));
        registry.Add(UsageWidgets.AiLimits, _ => new AggregateQuotaWidget(usage));
    }
}
