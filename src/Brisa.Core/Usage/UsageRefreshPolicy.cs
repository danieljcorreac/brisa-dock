namespace Brisa.Core;

public static class UsageRefreshPolicy
{
    public static bool IncludesProvider(
        string provider,
        string? requestedProvider,
        bool active,
        bool aggregateActive,
        bool manual
    ) =>
        (requestedProvider == null || requestedProvider == provider)
        && (active || aggregateActive || manual);
}
