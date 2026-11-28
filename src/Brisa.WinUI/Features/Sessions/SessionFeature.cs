using System.Globalization;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Brisa.WinUI;

using static Brisa.WinUI.MetricTiles;

internal sealed partial class SessionFeature(
    IDockSettings preferences,
    IDockPanels panels,
    IDockNotifications notifications,
    IDockWork work,
    IDockTiles tiles,
    TimeProvider time,
    Action<bool, bool> persist
) : IResidentFeature
{
    DockSettings settings => preferences.Settings;

    public void Restore()
    {
        countdown.Set(
            SessionCheckpointPolicy.RestoredTimer(
                settings.TimerRemainingSeconds,
                settings.TimerSeconds
            )
        );
        focusSession = new(settings.Focus);
        focusSession.Restore(settings.FocusState);
    }

    readonly SessionCheckpointPolicy checkpoints = new(time);

    public void RegisterPeriodicWork(PeriodicWork periodic)
    {
        periodic.Register(DockTickSlot.LocalWidgets, TickLocalWidgets);
        periodic.Register(DockTickSlot.Productivity, TickProductivity);
    }

    void SaveSessionState() => SaveSessionState(flush: false);

    public void FlushSessionState() => SaveSessionState(flush: true);

    public void SaveSessionState(bool flush, bool propagateFailure = false)
    {
        checkpoints.Capture(settings, focusSession, countdown);
        persist(flush, propagateFailure);
    }

    static string DurationText(TimeSpan t) =>
        t.TotalHours >= 1
            ? $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}"
            : $"{(int)t.TotalMinutes:00}:{t.Seconds:00}";

    /// <summary>Remaining countdown time, rounded up so 00:00 coincides with completion.</summary>
    static string CountdownText(TimeSpan remaining) => DurationText(Countdown.Displayed(remaining));

    /// <summary>
    /// Writes a compact tile value only when it changed, shrinking the font for text longer than
    /// five characters ("01:00:00") so it fits the 18 pt face.
    /// </summary>
    static void SetTileValue(TextBlock value, string text)
    {
        if (value.Text == text)
            return;
        value.Text = text;
        double size = TileTextFit.FontSize(text);
        if (value.FontSize != size)
            value.FontSize = size;
    }

    static void SetText(TextBlock label, string value)
    {
        if (label.Text != value)
            label.Text = value;
    }
}
