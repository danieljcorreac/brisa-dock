using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class UsageRefreshPolicyTests
{
    [Theory]
    [InlineData(null, false, false, false, false)]
    [InlineData(null, true, false, false, true)]
    [InlineData(null, false, true, false, true)]
    [InlineData(WidgetIds.Claude, false, false, true, true)]
    [InlineData(WidgetIds.Chatgpt, true, true, true, false)]
    public void Refresh_respects_the_requested_provider_and_widget_demand(
        string? requested,
        bool active,
        bool aggregateActive,
        bool manual,
        bool expected
    ) =>
        Assert.Equal(
            expected,
            UsageRefreshPolicy.IncludesProvider(
                WidgetIds.Claude,
                requested,
                active,
                aggregateActive,
                manual
            )
        );
}
