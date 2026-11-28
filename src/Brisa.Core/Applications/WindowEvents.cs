namespace Brisa.Core;

public enum WindowEventResponse
{
    /// <summary>Read the running windows after the short burst delay.</summary>
    Burst,

    /// <summary>A title changed again soon after the last one: read once the throttle ends.</summary>
    Defer,
}

/// <summary>
/// How the dock answers Windows window events. Windows that open, close, show, hide or take the
/// foreground are read after a short burst; title changes (browsers, terminals and players
/// rename their windows constantly) are read at most once per <see cref="NameThrottle"/>, so a
/// busy title never triggers a full window enumeration every 150 ms. A deferred title change is
/// still read when the throttle ends, and any other event in between reads at once.
/// </summary>
public static class WindowEvents
{
    public const uint ObjectNameChange = 0x800C;

    public static readonly TimeSpan NameThrottle = TimeSpan.FromSeconds(2);

    public static WindowEventResponse Respond(uint kind, TimeSpan sinceLastNameBurst) =>
        kind != ObjectNameChange || sinceLastNameBurst >= NameThrottle
            ? WindowEventResponse.Burst
            : WindowEventResponse.Defer;
}
