using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class RunningAppSignatureTests
{
    static IReadOnlyList<RunningApp> Apps(params AppWindowInfo[] windows) =>
        RunningApps.Group(windows);

    [Fact]
    public void A_title_change_keeps_the_signature() =>
        Assert.Equal(
            RunningApps.Signature(Apps(new AppWindowInfo(1, "Inbox", @"C:\Apps\Mail.exe", "Mail"))),
            RunningApps.Signature(
                Apps(new AppWindowInfo(1, "Inbox (3)", @"C:\Apps\Mail.exe", "Mail"))
            )
        );

    [Fact]
    public void A_new_window_changes_the_signature() =>
        Assert.NotEqual(
            RunningApps.Signature(Apps(new AppWindowInfo(1, "One", @"C:\Apps\Mail.exe", "Mail"))),
            RunningApps.Signature(
                Apps(
                    new AppWindowInfo(1, "One", @"C:\Apps\Mail.exe", "Mail"),
                    new AppWindowInfo(2, "Two", @"C:\Apps\Mail.exe", "Mail")
                )
            )
        );

    [Fact]
    public void A_closed_application_changes_the_signature() =>
        Assert.NotEqual(
            RunningApps.Signature(
                Apps(
                    new AppWindowInfo(1, "Mail", @"C:\Apps\Mail.exe", "Mail"),
                    new AppWindowInfo(5, "Notes", @"C:\Apps\Notes.exe", "Notes")
                )
            ),
            RunningApps.Signature(Apps(new AppWindowInfo(1, "Mail", @"C:\Apps\Mail.exe", "Mail")))
        );

    [Fact]
    public void A_better_launch_target_changes_the_signature() =>
        Assert.NotEqual(
            RunningApps.Signature(
                Apps(
                    new AppWindowInfo(
                        1,
                        "Chat",
                        @"C:\Apps\Chat\app-1.0\Chat.exe",
                        "Chat",
                        ApplicationIdentity: "chat"
                    )
                )
            ),
            RunningApps.Signature(
                Apps(
                    new AppWindowInfo(
                        1,
                        "Chat",
                        @"C:\Apps\Chat\app-1.0\Chat.exe",
                        "Chat",
                        LaunchTarget: @"C:\Start\Chat.lnk",
                        ApplicationIdentity: "chat"
                    )
                )
            )
        );

    [Fact]
    public void No_running_applications_have_an_empty_signature() =>
        Assert.Equal("", RunningApps.Signature([]));
}

public sealed class WindowEventTests
{
    [Theory]
    [InlineData(0x0003u)] // Foreground
    [InlineData(0x8001u)] // Destroyed
    [InlineData(0x8002u)] // Shown
    [InlineData(0x8003u)] // Hidden
    public void Opening_closing_and_focus_events_always_read_at_once(uint kind) =>
        Assert.Equal(WindowEventResponse.Burst, WindowEvents.Respond(kind, TimeSpan.Zero));

    [Fact]
    public void A_title_change_reads_at_once_after_a_quiet_period() =>
        Assert.Equal(
            WindowEventResponse.Burst,
            WindowEvents.Respond(WindowEvents.ObjectNameChange, TimeSpan.FromSeconds(2))
        );

    [Fact]
    public void A_title_change_soon_after_another_is_deferred() =>
        Assert.Equal(
            WindowEventResponse.Defer,
            WindowEvents.Respond(WindowEvents.ObjectNameChange, TimeSpan.FromMilliseconds(400))
        );
}
