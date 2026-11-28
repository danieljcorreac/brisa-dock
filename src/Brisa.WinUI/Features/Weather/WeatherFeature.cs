using System.Text.Json;
using Brisa.Core;
using Microsoft.UI.Xaml;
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
    Action? updateTile;
    DockSettings settings => preferences.Settings;
    WeatherReading? weather;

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
        RestoreCache();
    }

    public string Id => WidgetIds.Weather;

    public void RestoreCache()
    {
        weather = settings.WeatherCache?.Reading;
        ResetPoll();
    }

    public void ResetPoll() => lastWeatherPoll = DateTimeOffset.MinValue;

    public void SetFixture(WeatherReading reading) => weather = reading;

    public void Poll()
    {
        if (
            work.IsWidgetActive(Id)
            && time.GetLocalNow() - lastWeatherPoll > TimeSpan.FromMinutes(15)
        )
            work.RunBackground(Id, _ => RefreshWeatherAsync());
    }

    public void Tick(DateTimeOffset now) => updateTile?.Invoke();

    public void Dispose() => updateTile = null;

    string? weatherError;
    bool weatherBusy;
    DateTimeOffset lastWeatherPoll = DateTimeOffset.MinValue;

    public void Deactivate() => Dispose();

    public FrameworkElement BuildTile(Action openPanel)
    {
        var d = Definition(WidgetIds.Weather);
        var tile = new CaptionedTile(d, spacedCaption: true);
        var value = tile.Value;
        var caption = tile.Caption;
        var weatherFace = Ui.Stack(5, true);
        weatherFace.HorizontalAlignment = HorizontalAlignment.Center;
        weatherFace.Children.Add(Ui.Glyph("\uE753", 20, Ui.Palette.WeatherIcon));
        weatherFace.Children.Add(value);
        tile.Face.Children.Add(weatherFace);
        void Update()
        {
            var next = weather != null ? $"{weather.Temperature:0}\u00b0" : "";
            if (value.Text != next)
                value.Text = next;
            value.Visibility = weather == null ? Visibility.Collapsed : Visibility.Visible;
            caption.Text =
                weather != null
                    ? settings.WeatherLocation?.Name.ToUpperInvariant()
                    : "ELIGE CIUDAD";
        }
        updateTile = Update;
        return tiles.Tile(tile.Body, d.Name, openPanel, d.Width);
    }

    async Task RefreshWeatherAsync()
    {
        if (LaunchOptions.Current.ReviewFixtures)
            return;
        if (work.Closing || weatherBusy || settings.WeatherLocation == null)
            return;
        var requestedPlace = settings.WeatherLocation;
        weatherBusy = true;
        lastWeatherPoll = time.GetLocalNow();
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
                settings.WeatherCache = new(requestedPlace, reading);
                preferences.Save();
            }
            else
                lastWeatherPoll = DateTimeOffset.MinValue;
        }
        catch (OperationCanceledException)
        {
            if (settings.WeatherLocation == requestedPlace)
                weatherError = "La consulta no se ha completado.";
        }
        catch (Exception e)
            when (e is HttpRequestException or JsonException or InvalidOperationException)
        {
            if (settings.WeatherLocation == requestedPlace)
                weatherError =
                    "No se pudo consultar el tiempo. Se conserva la última lectura disponible.";
        }
        finally
        {
            weatherBusy = false;
        }
        if (work.Lifetime.IsCancellationRequested)
            return;
        work.RefreshWidget(WidgetIds.Weather);
        panels.RefreshLivePage(PageIds.Weather);
    }

    public void OpenPanel()
    {
        var body = Ui.Stack(12);
        var summary = Ui.Stack(6);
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
        Button? refresh = null;
        if (settings.WeatherLocation != null)
        {
            refresh = Ui.Button(
                weatherBusy ? "Consultando…" : "Actualizar tiempo",
                "Actualizar tiempo",
                () =>
                {
                    _ = RefreshWeatherAsync();
                    Update();
                }
            );
            refresh.IsEnabled = !weatherBusy;
            body.Children.Add(refresh);
            body.Children.Add(Ui.Button("Desconectar ciudad", "Desconectar el tiempo", () =>
                {
                    settings.WeatherLocation = null;
                    settings.WeatherCache = null;
                    weather = null;
                    weatherError = null;
                    preferences.Save();
                    work.RefreshWidget(WidgetIds.Weather);
                    OpenPanel();
                }));
        }
        var searchPanel = Ui.Stack(10);
        var city = new TextBox
        {
            PlaceholderText = "Ciudad, país",
            MaxLength = 100,
            CornerRadius = new Microsoft.UI.Xaml.CornerRadius(12),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(city, "Ciudad para el tiempo");
        searchPanel.Children.Add(city);
        var status = Ui.Text(
            "La búsqueda envía la ciudad a Open-Meteo. No se utiliza tu ubicación del dispositivo.",
            11,
            Ui.MutedColor
        );
        searchPanel.Children.Add(status);
        var results = Ui.Stack(7);
        searchPanel.Children.Add(
            Ui.Button(
                "Buscar ciudad",
                "Buscar ciudad para el tiempo",
                async () =>
                {
                    if (city.Text.Trim().Length < 2)
                    {
                        status.Text = "Escribe al menos dos letras.";
                        return;
                    }
                    status.Text = "Buscando…";
                    results.Children.Clear();
                    try
                    {
                        var places = await new OpenMeteoWeather().SearchAsync(
                            city.Text,
                            work.Lifetime
                        );
                        status.Text =
                            places.Count == 0 ? "No se encontraron ciudades." : "Elige la ciudad:";
                        foreach (var place in places)
                            results.Children.Add(
                                Ui.Button(
                                    place.Name + " · " + place.Region,
                                    "Elegir " + place.Name + " " + place.Region,
                                    () =>
                                    {
                                        settings.WeatherLocation = place;
                                        weather = null;
                                        weatherError = null;
                                        lastWeatherPoll = DateTimeOffset.MinValue;
                                        preferences.Save();
                                        _ = RefreshWeatherAsync();
                                        OpenPanel();
                                    }
                                )
                            );
                    }
                    catch (OperationCanceledException)
                    {
                        status.Text = "La búsqueda no se ha completado.";
                    }
                    catch (Exception e)
                        when (e
                                is HttpRequestException
                                    or JsonException
                                    or InvalidOperationException
                        )
                    {
                        status.Text = "No se pudo buscar. Comprueba tu conexión.";
                    }
                },
                true
            )
        );
        searchPanel.Children.Add(results);
        if (settings.WeatherLocation != null)
            body.Children.Add(
                new Expander
                {
                    Header = "Cambiar ciudad",
                    Content = searchPanel,
                    HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Stretch,
                }
            );
        else
            body.Children.Add(searchPanel);
        body.Children.Add(
            Ui.Button("Datos de Open-Meteo ↗", "Abrir Open-Meteo", () =>
                windowServices.Launch("https://open-meteo.com/")
            )
        );
        panels.ShowLivePage(
            new(PageIds.Weather, "El tiempo", "TU CIUDAD · OPEN-METEO", body, Update)
        );

        void Update()
        {
            var place = settings.WeatherLocation;
            var snapshot = weather;
            bool hasReading = snapshot != null && place != null;
            summaryCard.Visibility = hasReading ? Visibility.Visible : Visibility.Collapsed;
            empty.Visibility = hasReading ? Visibility.Collapsed : Visibility.Visible;
            if (snapshot != null && place != null)
            {
                SetText(temperature, $"{snapshot.Temperature:0}°");
                SetText(description, snapshot.Description);
                bool hasRange = snapshot.Low.HasValue && snapshot.High.HasValue;
                range.Visibility = hasRange ? Visibility.Visible : Visibility.Collapsed;
                if (hasRange)
                    SetText(range, $"Máx. {snapshot.High:0}° · Mín. {snapshot.Low:0}°");
                SetText(
                    reading,
                    $"{place.Name}\nLectura: {snapshot.UpdatedAt.LocalDateTime:dd/MM HH:mm}"
                        + (
                            time.GetLocalNow() - snapshot.UpdatedAt > TimeSpan.FromMinutes(30)
                                ? " · Datos anteriores"
                                : ""
                        )
                );
            }
            else
                SetText(
                    empty,
                    place == null
                        ? "Elige la ciudad cuyo tiempo quieres ver."
                        : "Consulta el tiempo de " + place.Name + "."
                );
            error.Visibility = weatherError == null ? Visibility.Collapsed : Visibility.Visible;
            SetText(error, weatherError ?? "");
            if (refresh is { Content: TextBlock label })
            {
                SetText(label, weatherBusy ? "Consultando…" : "Actualizar tiempo");
                refresh.IsEnabled = !weatherBusy;
            }
        }
    }

    static void SetText(TextBlock label, string value)
    {
        if (label.Text != value)
            label.Text = value;
    }
}
