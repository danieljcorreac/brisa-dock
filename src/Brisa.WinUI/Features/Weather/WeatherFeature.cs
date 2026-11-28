using System.Text.Json;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using static Brisa.WinUI.MetricTiles;

namespace Brisa.WinUI;

internal sealed class WeatherFeature : IDockWidget
{
    readonly IDockSettings preferences;
    readonly IDockPanels panels;
    readonly IDockWork work;
    readonly IDockWindow windowServices;
    readonly IDockTiles tiles;
    readonly TimeProvider time;
    readonly WeatherSchedule schedule;
    Action? updateTile;
    DockSettings settings => preferences.Settings;
    WeatherReading? weather;
    string? weatherError;
    bool weatherBusy;

    public WeatherFeature(
        IDockSettings preferences,
        IDockPanels panels,
        IDockWork work,
        IDockWindow windowServices,
        IDockTiles tiles,
        TimeProvider time
    )
    {
        this.preferences = preferences;
        this.panels = panels;
        this.work = work;
        this.windowServices = windowServices;
        this.tiles = tiles;
        this.time = time;
        schedule = new(time);
        RestoreCache();
    }

    public string Id => WidgetIds.Weather;

    // Readings arrive through RefreshWidget; the scheduled tick only ages the stale mark.
    public TimeSpan TickInterval => TimeSpan.FromSeconds(30);

    public void RestoreCache()
    {
        weather = settings.WeatherCache?.Reading;
        ResetPoll();
    }

    public void ResetPoll() => schedule.Reset();

    /// <summary>After an unlock: retries now only when the last fetch failed.</summary>
    public void RetryAfterFailure() => schedule.RetryAfterFailure();

    /// <summary>
    /// Review fixtures only: shows <paramref name="reading"/>, or a first query under way when it
    /// is null and <paramref name="pending"/> is set. Open-Meteo is never asked in review mode.
    /// </summary>
    public void SetFixture(WeatherReading? reading, bool pending = false)
    {
        weather = reading;
        weatherError = null;
        weatherBusy = reading == null && pending;
    }

    public void Poll()
    {
        if (
            work.IsWidgetActive(Id)
            && settings.WeatherLocation != null
            && !weatherBusy
            && schedule.IsDue
            && !LaunchOptions.Current.ReviewFixtures
        )
            work.RunBackground(Id, _ => RefreshWeatherAsync());
    }

    public void Tick(DateTimeOffset now) => updateTile?.Invoke();

    public void Dispose() => updateTile = null;

    public void Deactivate() => Dispose();

    static (string Glyph, string Color) SkyGlyph(WeatherReading? reading)
    {
        var palette = Ui.Palette;
        bool day = reading?.IsDay ?? true;
        return (reading == null ? WeatherSky.Unknown : WeatherConditions.Sky(reading.Code)) switch
        {
            WeatherSky.Clear => day ? ("", palette.WeatherIcon) : ("", palette.WeatherNight),
            WeatherSky.PartlyCloudy => ("", day ? palette.WeatherIcon : palette.WeatherNight),
            WeatherSky.Rain => ("", palette.WeatherRain),
            WeatherSky.Snow => ("", palette.WeatherRain),
            WeatherSky.Storm => ("", palette.WeatherIcon),
            _ => ("", palette.WeatherCloud),
        };
    }

    static string Degrees(double value) => $"{WeatherConditions.Degrees(value)}°";

    static string Range(WeatherReading reading) =>
        reading is { High: { } high, Low: { } low }
            ? $"Máx. {Degrees(high)} · Mín. {Degrees(low)}"
            : "";

    string Describe(WeatherLocation? place, WeatherReading? reading, bool stale)
    {
        if (place == null)
            return "El tiempo · elige una ciudad";
        if (reading == null)
            return weatherBusy
                ? $"{place.Name} · consultando el tiempo"
                : $"{place.Name} · sin datos todavía";
        var parts = new List<string>
        {
            place.Name,
            Degrees(reading.Temperature),
            reading.Description,
        };
        if (Range(reading) is { Length: > 0 } range)
            parts.Add(range);
        parts.Add(
            "actualizado "
                + reading.UpdatedAt.ToLocalTime().ToString("HH:mm", Ui.Spanish)
                + (stale ? ", datos anteriores" : "")
        );
        return string.Join(" · ", parts);
    }

    public FrameworkElement BuildTile(Action openPanel)
    {
        var d = Definition(WidgetIds.Weather);
        var tile = new CaptionedTile(d, spacedCaption: true);
        var value = tile.Value;
        var caption = tile.Caption;
        var weatherFace = Ui.Stack(5, true);
        weatherFace.HorizontalAlignment = HorizontalAlignment.Center;
        var glyph = Ui.Glyph("", 20, Ui.Palette.WeatherCloud);
        weatherFace.Children.Add(glyph);
        weatherFace.Children.Add(value);
        tile.Face.Children.Add(weatherFace);
        var button = tiles.Tile(tile.Body, d.Name, openPanel, d.Width);
        var description = new TileDescription(button);
        string? shownValue = null;
        string? shownGlyph = null;
        bool? shownStale = null;
        void Update()
        {
            var place = settings.WeatherLocation;
            var reading = place == null ? null : weather;
            bool stale = reading != null && WeatherConditions.IsStale(reading, time.GetLocalNow());
            string next =
                reading != null ? Degrees(reading.Temperature)
                : place != null ? "—"
                : "";
            if (shownValue != next)
            {
                bool animate = shownValue is { Length: > 0 } && reading != null;
                value.Text = next;
                value.Visibility = next.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
                shownValue = next;
                if (animate)
                    Ui.Crossfade(value);
            }
            var (code, color) = SkyGlyph(reading);
            if (shownGlyph != code + color)
            {
                glyph.Glyph = code;
                glyph.Foreground = Ui.TextBrush(color);
                shownGlyph = code + color;
            }
            if (shownStale != stale)
            {
                // Earlier data stays readable but steps back; the tooltip says why.
                weatherFace.Opacity = stale ? .55 : 1;
                shownStale = stale;
            }
            string label = place?.Name.ToUpper(Ui.Spanish) ?? "ELIGE CIUDAD";
            if (caption.Text != label)
                caption.Text = label;
            description.Set(Describe(place, reading, stale));
        }
        updateTile = Update;
        Update();
        return button;
    }

    async Task RefreshWeatherAsync()
    {
        if (LaunchOptions.Current.ReviewFixtures)
            return;
        if (work.Closing || weatherBusy || settings.WeatherLocation == null)
            return;
        var requestedPlace = settings.WeatherLocation;
        weatherBusy = true;
        schedule.Started();
        RefreshViews();
        try
        {
            var reading = await new OpenMeteoWeather(time).FetchAsync(
                requestedPlace,
                work.Lifetime
            );
            if (work.Closing)
                return;
            if (settings.WeatherLocation == requestedPlace)
            {
                weather = reading;
                weatherError = null;
                schedule.Succeeded();
                settings.WeatherCache = new(requestedPlace, reading);
                preferences.Save();
            }
            else
                schedule.Restart();
        }
        catch (OperationCanceledException)
        {
            schedule.Failed();
            if (settings.WeatherLocation == requestedPlace)
                weatherError = "La consulta no se ha completado. Se reintentará en unos minutos.";
        }
        catch (Exception e)
            when (e is HttpRequestException or JsonException or InvalidOperationException)
        {
            schedule.Failed();
            if (settings.WeatherLocation == requestedPlace)
                weatherError =
                    weather == null
                        ? "No se pudo consultar el tiempo. Se reintentará en unos minutos."
                        : "No se pudo consultar el tiempo. Se conserva la última lectura y se reintentará en unos minutos.";
        }
        finally
        {
            weatherBusy = false;
        }
        if (work.Lifetime.IsCancellationRequested)
            return;
        RefreshViews();
    }

    void RefreshViews()
    {
        work.RefreshWidget(WidgetIds.Weather);
        panels.RefreshLivePage(PageIds.Weather);
    }

    public void OpenPanel() => ShowPanel(null);

    /// <param name="focus">
    /// Which control takes focus after an in-place rebuild (a choice or a disconnect removed the
    /// focused button); null keeps the page's usual initial focus.
    /// </param>
    void ShowPanel(Func<Control?, Control?, Control?>? focus)
    {
        var body = Ui.Stack(12);
        var summary = Ui.Stack(6);
        var sky = Ui.Glyph("", 30, Ui.Palette.WeatherCloud);
        sky.HorizontalAlignment = HorizontalAlignment.Center;
        summary.Children.Add(sky);
        var temperature = Ui.Text("", 54, bold: true);
        var description = Ui.Text("", 18);
        var range = Ui.Text("", 13, Ui.MutedColor);
        var reading = Ui.Text("", 11, Ui.MutedColor);
        foreach (var item in new[] { temperature, description, range, reading })
        {
            item.TextAlignment = TextAlignment.Center;
            summary.Children.Add(item);
        }
        var summaryCard = Ui.Card(summary);
        var empty = Ui.Text("", 14);
        var error = Ui.Text("", 12, Ui.MutedColor);
        body.Children.Add(summaryCard);
        body.Children.Add(empty);
        body.Children.Add(error);
        var place = settings.WeatherLocation;
        Button? refresh = null;
        if (place != null)
        {
            refresh = Ui.Button(
                weatherBusy ? "Consultando…" : "Actualizar tiempo",
                "Actualizar tiempo",
                () => _ = RefreshWeatherAsync()
            );
            body.Children.Add(refresh);
        }

        var searchPanel = Ui.Stack(10);
        var city = new TextBox
        {
            PlaceholderText = "Ciudad, país",
            MaxLength = 100,
            CornerRadius = new CornerRadius(12),
        };
        AutomationProperties.SetName(city, "Ciudad para el tiempo");
        AutomationProperties.SetHelpText(
            city,
            "Escribe la ciudad y, si quieres, el país separado por una coma. Pulsa Entrar para buscar."
        );
        searchPanel.Children.Add(city);
        var status = Ui.Text(
            "La búsqueda envía la ciudad a Open-Meteo. No se utiliza tu ubicación del dispositivo.",
            11,
            Ui.MutedColor
        );
        searchPanel.Children.Add(status);
        var results = Ui.Stack(7);
        Expander? change = null;
        async Task Search()
        {
            var query = WeatherQuery.Parse(city.Text);
            if (query.Name.Length < 2)
            {
                status.Text = "Escribe al menos dos letras.";
                return;
            }
            status.Text = "Buscando…";
            results.Children.Clear();
            try
            {
                var places = query.Filter(
                    await new OpenMeteoWeather().SearchAsync(query.Name, work.Lifetime)
                );
                status.Text =
                    places.Count == 0 ? "No se encontraron ciudades." : "Elige la ciudad:";
                foreach (var found in places)
                    results.Children.Add(
                        Ui.Button(
                            found.Region.Length > 0
                                ? found.Name + " · " + found.Region
                                : found.Name,
                            "Elegir " + found.Name + " " + found.Region,
                            () =>
                            {
                                settings.WeatherLocation = found;
                                settings.WeatherCache = null;
                                weather = null;
                                weatherError = null;
                                schedule.Restart();
                                preferences.Save();
                                _ = RefreshWeatherAsync();
                                work.RefreshWidget(WidgetIds.Weather);
                                ShowPanel((_, changeCity) => changeCity);
                            }
                        )
                    );
            }
            catch (OperationCanceledException)
            {
                status.Text = "La búsqueda no se ha completado.";
            }
            catch (Exception e)
                when (e is HttpRequestException or JsonException or InvalidOperationException)
            {
                status.Text = "No se pudo buscar. Comprueba tu conexión.";
            }
        }
        var search = Ui.ButtonAsync("Buscar ciudad", "Buscar ciudad para el tiempo", Search, true);
        city.KeyDown += async (_, e) =>
        {
            if (e.Key != Windows.System.VirtualKey.Enter)
                return;
            e.Handled = true;
            await ((App)Application.Current).RunUiActionAsync(Search);
        };
        searchPanel.Children.Add(search);
        searchPanel.Children.Add(results);
        if (place != null)
        {
            change = new Expander
            {
                Header = "Cambiar ciudad",
                Content = searchPanel,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            body.Children.Add(change);
            // Secondary: below the search, so the first actions are refresh and change.
            var disconnect = Ui.Button("Desconectar ciudad", "Desconectar ciudad del tiempo", () =>
            {
                settings.WeatherLocation = null;
                settings.WeatherCache = null;
                weather = null;
                weatherError = null;
                preferences.Save();
                work.RefreshWidget(WidgetIds.Weather);
                ShowPanel((cityBox, _) => cityBox);
            });
            body.Children.Add(disconnect);
        }
        else
            body.Children.Add(searchPanel);
        body.Children.Add(
            Ui.Button("Datos de Open-Meteo ↗", "Abrir Open-Meteo", () =>
                windowServices.Launch("https://open-meteo.com/")
            )
        );
        if (focus?.Invoke(city, change) is { } target)
        {
            void Focus(object sender, RoutedEventArgs e)
            {
                target.Loaded -= Focus;
                target.Focus(FocusState.Programmatic);
            }
            target.Loaded += Focus;
        }
        bool hadReading = place != null && weather != null;
        string? shownSky = null;
        panels.ShowLivePage(
            new(
                PageIds.Weather,
                "El tiempo",
                "TU CIUDAD · OPEN-METEO",
                body,
                Update,
                InitialFocus: place == null ? city : null
            )
        );

        void Update()
        {
            var current = settings.WeatherLocation;
            var snapshot = weather;
            bool hasReading = snapshot != null && current != null;
            summaryCard.Visibility = hasReading ? Visibility.Visible : Visibility.Collapsed;
            empty.Visibility = hasReading ? Visibility.Collapsed : Visibility.Visible;
            if (snapshot != null && current != null)
            {
                var (code, color) = SkyGlyph(snapshot);
                if (shownSky != code + color)
                {
                    sky.Glyph = code;
                    sky.Foreground = Ui.TextBrush(color);
                    shownSky = code + color;
                }
                bool stale = WeatherConditions.IsStale(snapshot, time.GetLocalNow());
                SetText(temperature, Degrees(snapshot.Temperature));
                SetText(description, snapshot.Description);
                string span = Range(snapshot);
                range.Visibility = span.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                SetText(range, span);
                SetText(
                    reading,
                    $"{current.Name}\nLectura: {snapshot.UpdatedAt.LocalDateTime:dd/MM HH:mm}"
                        + (stale ? " · Datos anteriores" : "")
                );
                if (!hadReading)
                {
                    hadReading = true;
                    if (summaryCard.IsLoaded)
                        Ui.Enter(summaryCard);
                }
            }
            else
                SetText(
                    empty,
                    current == null ? "Elige la ciudad cuyo tiempo quieres ver."
                        : weatherBusy ? "Consultando el tiempo de " + current.Name + "…"
                        : "Aún no hay datos de " + current.Name + "."
                );
            error.Visibility = weatherError == null ? Visibility.Collapsed : Visibility.Visible;
            SetText(error, weatherError ?? "");
            if (refresh is { Content: TextBlock label })
            {
                // Stays enabled so keyboard focus is kept; a second press while busy is ignored.
                SetText(label, weatherBusy ? "Consultando…" : "Actualizar tiempo");
            }
        }
    }

    static void SetText(TextBlock label, string value)
    {
        if (label.Text != value)
            label.Text = value;
    }
}
