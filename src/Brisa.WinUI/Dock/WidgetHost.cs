using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

public sealed partial class MainWindow : IDockHost
{
    void RegisterSimpleWidgets()
    {
        void Register(
            string id,
            Action open,
            Func<DateTimeOffset, SimpleWidget.Face> read,
            bool glyph = false,
            bool meter = false,
            bool clock = false
        ) =>
            widgets.Register(id, () =>
                new SimpleWidget(
                    this,
                    WidgetCatalog.Find(id)
                        ?? throw new InvalidOperationException($"Unknown widget '{id}'."),
                    open,
                    read,
                    glyph,
                    meter,
                    clock
                )
            );

        Register(
            WidgetIds.Clock,
            ShowCalendar,
            now => SimpleWidget.Clock(settings, now),
            clock: true
        );
        Register(WidgetIds.Date, ShowCalendar, SimpleWidget.Date);
        Register(WidgetIds.DayNumber, ShowCalendar, SimpleWidget.DayNumber);
        Register(
            WidgetIds.DayProgress,
            () => ShowProgress(WidgetIds.DayProgress),
            now => SimpleWidget.Progress(CalendarProgress.Day(now.LocalDateTime), "DEL DÍA"),
            meter: true
        );
        Register(
            WidgetIds.MonthProgress,
            () => ShowProgress(WidgetIds.MonthProgress),
            now => SimpleWidget.Progress(CalendarProgress.Month(now.LocalDateTime), "DEL MES"),
            meter: true
        );
        Register(
            WidgetIds.YearProgress,
            () => ShowProgress(WidgetIds.YearProgress),
            now => SimpleWidget.Progress(CalendarProgress.Year(now.LocalDateTime), "DEL AÑO"),
            meter: true
        );
        Register(WidgetIds.WorldTime, ShowWorldTime, _ =>
            SimpleWidget.WorldTime(settings, WorldNow())
        );
        Register(WidgetIds.Search, ShowSearch, _ => new("", "BUSCAR"), glyph: true);
        Register(WidgetIds.Keyboard, OpenKeyboard, _ => new("", "TECLADO"), glyph: true);
    }

    void OpenKeyboard()
    {
        try
        {
            DesktopUtilities.Keyboard();
        }
        catch
        {
            ShowMessage("Teclado", "Windows no ha permitido abrir el teclado en pantalla.");
        }
    }

    DockSettings IDockHost.Settings => settings;
    CancellationToken IDockHost.Lifetime => lifetime.Token;
    bool IDockHost.Closing => closing;

    void IDockHost.Save() => Save();

    void IDockHost.RebuildDock() => BuildDock();

    Button IDockHost.Tile(UIElement content, string name, Action action, double width) =>
        Tile(content, name, action, width);

    void IDockHost.ShowPage(
        string id,
        string title,
        string description,
        UIElement body,
        bool wide
    ) => ShowPage(id, title, description, body, wide);

    bool IDockHost.IsPageVisible(string id) => panel?.PageId == id && panel.AppWindow.IsVisible;

    bool IDockHost.Notify(string title, string message) =>
        windowsIntegration?.Notify(title, message) == true;

    sealed class LegacyWidget(MainWindow window, WidgetDefinition definition) : IDockWidget
    {
        public string Id => definition.Id;

        public FrameworkElement BuildTile() => window.BuildWidget(definition);

        public void Tick(DateTimeOffset now)
        {
            if (window.updates.TryGetValue(Id, out var update))
                update();
        }

        public void OpenPanel() =>
            throw new NotSupportedException(
                "Legacy widgets open panels through their tile handlers."
            );

        public void Dispose() { }
    }
}
