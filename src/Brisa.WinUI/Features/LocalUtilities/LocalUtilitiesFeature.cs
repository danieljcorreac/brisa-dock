using System.Diagnostics;
using System.Globalization;
using System.IO;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Path = System.IO.Path;

namespace Brisa.WinUI;

internal sealed class LocalUtilitiesFeature(
    IDockSettings preferences,
    IDockPanels panels,
    IDockWindow windowServices,
    IDockWork work,
    TimeProvider timeSource
)
{
    DockSettings settings => preferences.Settings;

    static void SetText(TextBlock block, string text)
    {
        if (block.Text != text)
            block.Text = text;
    }

    public void ShowProgress(string id)
    {
        var period =
            id == WidgetIds.DayProgress ? ProgressPeriod.Day
            : id == WidgetIds.MonthProgress ? ProgressPeriod.Month
            : ProgressPeriod.Year;
        var body = Ui.Stack(16);
        var content = Ui.Stack(10);
        var value = Ui.Text("", 48, bold: true);
        value.TextAlignment = TextAlignment.Center;
        content.Children.Add(value);
        var meter = new QuotaMeter(0, 7, Ui.MetricAccent);
        content.Children.Add(meter);
        var left = Ui.Text("", 14);
        left.TextAlignment = TextAlignment.Center;
        content.Children.Add(left);
        var detail = Ui.Text("", 12, Ui.MutedColor);
        detail.TextAlignment = TextAlignment.Center;
        content.Children.Add(detail);
        body.Children.Add(Ui.Card(content));
        body.Children.Add(
            Ui.Text(
                "Tiempo transcurrido según la fecha y hora local del equipo. La lectura se actualiza mientras este panel está abierto.",
                12,
                Ui.MutedColor
            )
        );
        void Update()
        {
            var now = timeSource.GetLocalNow().DateTime;
            double percent = Math.Clamp(CalendarProgress.Percent(period, now), 0, 100);
            SetText(value, percent.ToString("0.00", Ui.Spanish) + " %");
            // A per-second reading: show it without motion.
            meter.Set(percent, Ui.MetricAccent, animate: false);
            SetText(
                left,
                "Faltan " + SimpleWidget.RemainingText(CalendarProgress.Remaining(period, now))
            );
            SetText(
                detail,
                period switch
                {
                    ProgressPeriod.Day => now.ToString("dddd d 'de' MMMM · HH:mm", Ui.Spanish),
                    ProgressPeriod.Month =>
                        $"Día {now.Day} de {DateTime.DaysInMonth(now.Year, now.Month)} · {now.ToString("MMMM yyyy", Ui.Spanish)}",
                    _ =>
                        $"Día {now.DayOfYear} de {(DateTime.IsLeapYear(now.Year) ? 366 : 365)} · {now.Year}",
                }
            );
        }
        Update();
        panels.ShowPage(
            id,
            period switch
            {
                ProgressPeriod.Day => "Tu día",
                ProgressPeriod.Month => "Tu mes",
                _ => "Tu año",
            },
            "PROGRESO · EN DIRECTO",
            body
        );
        panels.SetLivePanelUpdate(Update);
    }

    // The chosen zone is looked up once per id; a zone missing on this system stays missing
    // (shown as "Zona no disponible") instead of silently reading UTC.
    (string Id, TimeZoneInfo? Zone)? worldZone;

    TimeZoneInfo? WorldZone()
    {
        string id = settings.WorldTimeZone;
        if (worldZone is { } cached && cached.Id == id)
            return cached.Zone;
        TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone);
        worldZone = (id, zone);
        return zone;
    }

    /// <summary>The time at the chosen place for <paramref name="now"/>, and its zone if known.</summary>
    public (DateTimeOffset Time, TimeZoneInfo? Zone) WorldNow(DateTimeOffset now)
    {
        var zone = WorldZone();
        return (zone == null ? now.ToUniversalTime() : TimeZoneInfo.ConvertTime(now, zone), zone);
    }

    public void ShowWorldTime()
    {
        var body = Ui.Stack(12);
        var clock = Ui.Stack(6);
        var place = Ui.Text("", 14, Ui.MutedColor, true);
        place.TextAlignment = TextAlignment.Center;
        var time = Ui.Text("", 46, bold: true);
        time.TextAlignment = TextAlignment.Center;
        var date = Ui.Text("", 14, Ui.MutedColor);
        date.TextAlignment = TextAlignment.Center;
        clock.Children.Add(place);
        clock.Children.Add(time);
        clock.Children.Add(date);
        body.Children.Add(Ui.Card(clock));
        var offset = Ui.Text("", 12, Ui.MutedColor);
        body.Children.Add(offset);
        void Update()
        {
            var local = timeSource.GetLocalNow();
            var (world, zone) = WorldNow(local);
            if (zone == null)
            {
                SetText(place, "ZONA NO DISPONIBLE");
                SetText(time, "—");
                SetText(date, "Esta zona horaria no existe en este equipo. Elige otra.");
                SetText(offset, "");
                return;
            }
            SetText(place, SimpleWidget.PlaceName(zone).ToUpper(Ui.Spanish));
            SetText(time, ClockFormat.Time(world, settings.Clock12Hour, settings.ClockSeconds));
            int days = WorldClock.DayOffset(world, local);
            string text = world.ToString("dddd d 'de' MMMM", Ui.Spanish);
            SetText(
                date,
                char.ToUpper(text[0], Ui.Spanish)
                    + text[1..]
                    + days switch
                    {
                        1 => " · mañana",
                        -1 => " · ayer",
                        _ => "",
                    }
            );
            SetText(
                offset,
                WorldClock.OffsetLabel(world.Offset)
                    + " · "
                    + SimpleWidget.Difference(world.Offset - local.Offset)
            );
        }
        Update();

        // Zone picker: shortcuts, a search box and the matching zones.
        var zones = TimeZoneInfo.GetSystemTimeZones();
        var list = new ListView
        {
            SelectionMode = ListViewSelectionMode.Single,
            MaxHeight = 260,
            DisplayMemberPath = "DisplayName",
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(list, "Zonas horarias");
        var search = new TextBox { PlaceholderText = "Buscar ciudad o zona", MaxLength = 60 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(search, "Buscar zona horaria");
        bool filling = false;
        void Fill()
        {
            string query = search.Text.Trim();
            var matches = zones
                .Where(zone =>
                    query.Length == 0
                    || zone.DisplayName.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                    || zone.Id.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || SimpleWidget
                        .PlaceName(zone)
                        .Contains(query, StringComparison.CurrentCultureIgnoreCase)
                )
                .ToList();
            filling = true;
            try
            {
                list.ItemsSource = matches;
                list.SelectedItem = matches.FirstOrDefault(z => z.Id == settings.WorldTimeZone);
            }
            finally
            {
                filling = false;
            }
        }
        void Choose(string id)
        {
            if (settings.WorldTimeZone == id)
                return;
            settings.WorldTimeZone = id;
            preferences.Save();
            Update();
            work.RefreshWidget(WidgetIds.WorldTime);
            filling = true;
            try
            {
                list.SelectedItem = (list.ItemsSource as List<TimeZoneInfo>)?.FirstOrDefault(z =>
                    z.Id == id
                );
            }
            finally
            {
                filling = false;
            }
        }
        list.SelectionChanged += (_, _) =>
        {
            if (!filling && list.SelectedItem is TimeZoneInfo zone)
                Choose(zone.Id);
        };
        search.TextChanged += (_, _) => Fill();
        var shortcuts = new Grid { ColumnSpacing = 8 };
        shortcuts.ColumnDefinitions.Add(new());
        shortcuts.ColumnDefinitions.Add(new());
        shortcuts.Children.Add(
            Ui.Button("Mi zona horaria", "Usar mi zona horaria", () =>
                Choose(timeSource.LocalTimeZone.Id)
            )
        );
        var utc = Ui.Button("UTC", "Usar UTC", () => Choose(TimeZoneInfo.Utc.Id));
        Grid.SetColumn(utc, 1);
        shortcuts.Children.Add(utc);
        body.Children.Add(Ui.Text("ZONA HORARIA", 11, Ui.MutedColor, true));
        body.Children.Add(shortcuts);
        body.Children.Add(search);
        body.Children.Add(list);
        Fill();
        var page = new LiveDockPage(
            PageIds.WorldTime,
            "En otra parte",
            "HORA MUNDIAL · EN DIRECTO",
            body,
            Update,
            InitialFocus: search
        );
        // Searching shortens or lengthens the zone list; the panel height follows it.
        LivePageLayout.FollowHeight(panels, page, body);
        panels.ShowLivePage(page);
        // Bring the chosen zone into view once the list is laid out.
        list.Loaded += (_, _) =>
        {
            if (list.SelectedItem != null)
                list.ScrollIntoView(list.SelectedItem);
        };
    }

    /// <summary>
    /// Whether a typed path exists, read off the interface thread: a dead network share can
    /// block for many seconds. Null when it did not answer in time.
    /// </summary>
    static async Task<bool?> PathExists(string path)
    {
        try
        {
            return await Task.Run(() => Directory.Exists(path) || File.Exists(path))
                .WaitAsync(TimeSpan.FromSeconds(2));
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    static string SearchHint(SearchTargetKind kind, SearchEngine engine) =>
        kind switch
        {
            SearchTargetKind.Web =>
                $"Intro busca en la web con {SearchEngines.Name(engine)}, en tu navegador.",
            SearchTargetKind.Address => "Intro abre la dirección en tu navegador.",
            SearchTargetKind.Path => "Intro abre la carpeta o el archivo.",
            SearchTargetKind.Shell => "Intro abre esa ubicación de Windows.",
            _ => "Escribe una búsqueda, una dirección web o la ruta de una carpeta o un archivo.",
        };

    public void ShowSearch()
    {
        var body = Ui.Stack(10);
        var input = new TextBox
        {
            PlaceholderText = "Busca en la web o escribe una ruta",
            CornerRadius = new CornerRadius(12),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
            input,
            "Buscar en la web o abrir una ruta"
        );
        var engine = SearchEngines.Read(settings);
        var hint = Ui.Text(SearchHint(SearchTargetKind.Empty, engine), 12, Ui.MutedColor);
        var status = Ui.Status(12, Ui.TextColor);
        status.Visibility = Visibility.Collapsed;
        bool busy = false;
        Button? go = null;
        SearchTarget Current() =>
            SearchTarget.Classify(input.Text, Environment.ExpandEnvironmentVariables, engine);
        void Say(string text)
        {
            SetText(status, text);
            status.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        void Describe()
        {
            var target = Current();
            string name = SearchEngines.Name(engine);
            SetText(hint, SearchHint(target.Kind, engine));
            if (go?.Content is TextBlock label)
                SetText(label, target.Opens ? "Abrir" : "Buscar con " + name);
            if (go != null)
            {
                string action = target.Opens ? "Abrir" : "Buscar en la web con " + name;
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(go, action);
                ToolTipService.SetToolTip(go, action);
            }
        }
        async Task Open()
        {
            if (busy)
                return;
            var target = Current();
            if (target.Kind == SearchTargetKind.Empty)
            {
                Say("Escribe algo primero.");
                Ui.FocusSoon(input);
                return;
            }
            if (target.Kind == SearchTargetKind.Path)
            {
                busy = true;
                go!.IsEnabled = false;
                bool? exists;
                try
                {
                    exists = await PathExists(target.Target);
                }
                finally
                {
                    busy = false;
                    go.IsEnabled = true;
                }
                if (exists != true)
                {
                    Say(
                        exists == null
                            ? "Esa ruta no responde. Comprueba la conexión o la unidad."
                            : "No se encuentra esa carpeta o archivo."
                    );
                    Ui.FocusSoon(input);
                    return;
                }
            }
            if (!windowServices.TryLaunch(target.Target))
            {
                Say("Windows no ha podido abrirlo.");
                return;
            }
            // Done: the box is ready for the next search if the panel stays open.
            input.Text = "";
            Say("");
        }
        go = Ui.ButtonAsync("Buscar", "Buscar en la web", Open, true);
        Describe();
        // The engine choice sits after the search button: the box keeps the initial focus and
        // Tab reaches the choice last. The arrow keys move the selection within it.
        var engines = SearchEngines.All;
        RadioCards picker = null!;
        picker = new RadioCards(2, index =>
        {
            picker.Select(index);
            if (!SearchEngines.Write(settings, engines[index]))
                return;
            engine = engines[index];
            preferences.Save();
            Describe();
        });
        picker.Set(
            [
                .. engines.Select(option =>
                {
                    string name = SearchEngines.Name(option);
                    var check = Ui.Glyph("\uE73E", 11, Ui.Palette.EditingAccent);
                    check.VerticalAlignment = VerticalAlignment.Center;
                    var label = Ui.Text(name, 12);
                    label.TextWrapping = TextWrapping.NoWrap;
                    var row = Ui.Stack(5, true);
                    row.HorizontalAlignment = HorizontalAlignment.Center;
                    row.Children.Add(check);
                    row.Children.Add(label);
                    return (
                        (UIElement)row,
                        (UIElement?)check,
                        (Func<bool, string>)(
                            selected => "Buscar con " + name + (selected ? ", seleccionado" : "")
                        )
                    );
                }),
            ],
            engines.ToList().IndexOf(engine)
        );
        foreach (var card in picker.Cards)
        {
            card.Padding = new Thickness(6, 7, 6, 7);
            card.CornerRadius = new CornerRadius(10);
        }
        var choice = Ui.Stack(6);
        choice.Children.Add(Ui.Text("BUSCAR CON", 11, Ui.MutedColor, true));
        choice.Children.Add(picker.View);
        // After a pause in typing, a local path is checked off the interface thread and the hint
        // says when it is missing. Network paths are checked only when opened, so typing a server
        // name does not probe the network.
        var pathCheck = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        bool checking = false;
        pathCheck.Tick += async (_, _) =>
        {
            pathCheck.Stop();
            if (checking)
            {
                pathCheck.Start();
                return;
            }
            string text = input.Text;
            var target = Current();
            if (
                target.Kind != SearchTargetKind.Path
                || target.Target.StartsWith(@"\\", StringComparison.Ordinal)
            )
                return;
            checking = true;
            bool? exists;
            try
            {
                exists = await PathExists(target.Target);
            }
            finally
            {
                checking = false;
            }
            if (exists != true && input.Text == text)
                SetText(
                    hint,
                    exists == null
                        ? "Esa ruta no responde. Comprueba la conexión o la unidad."
                        : "No se encuentra esa carpeta o archivo."
                );
        };
        input.Unloaded += (_, _) => pathCheck.Stop();
        input.TextChanged += (_, _) =>
        {
            Describe();
            Say("");
            pathCheck.Stop();
            if (Current().Kind == SearchTargetKind.Path)
                pathCheck.Start();
        };
        input.KeyDown += async (_, e) =>
        {
            if (e.Key != Windows.System.VirtualKey.Enter)
                return;
            e.Handled = true;
            await ((App)Application.Current).RunUiActionAsync(Open);
        };
        body.Children.Add(input);
        body.Children.Add(hint);
        body.Children.Add(status);
        body.Children.Add(go);
        body.Children.Add(choice);
        panels.ShowPage(PageIds.Search, "Buscar o abrir", "BÚSQUEDA", body, initialFocus: input);
    }
}
