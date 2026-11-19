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
    Action? updateTile;
    DockSettings settings => preferences.Settings;
    WeatherReading? weather;

    public WeatherFeature(
        IDockSettings preferences,
        IDockPanels panels,
        IDockWork work,
        IDockWindow windowServices,
        IDockTiles tiles
    )
    {
        this.preferences = preferences;
        this.panels = panels;
        this.work = work;
        this.windowServices = windowServices;
        this.tiles = tiles;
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
            && DateTimeOffset.Now - lastWeatherPoll > TimeSpan.FromMinutes(15)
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
        var stack = Ui.Stack(2);
        stack.Width = d.Width - 12;
        stack.HorizontalAlignment = HorizontalAlignment.Center;
        var value = Ui.Text("", 18, bold: true);
        value.TextAlignment = TextAlignment.Center;
        value.TextWrapping = TextWrapping.NoWrap;
        value.HorizontalAlignment = HorizontalAlignment.Center;
        var caption = Ui.Text(d.Name.ToUpperInvariant(), 10, Ui.MutedColor);
        caption.CharacterSpacing = 100;
        caption.Height = 14;
        caption.TextWrapping = TextWrapping.NoWrap;
        caption.MaxWidth = d.Width - 12;
        caption.TextTrimming = TextTrimming.CharacterEllipsis;
        caption.TextAlignment = TextAlignment.Center;
        caption.HorizontalAlignment = HorizontalAlignment.Center;
        var face = new Grid { Height = 34, HorizontalAlignment = HorizontalAlignment.Stretch };
        var weatherFace = Ui.Stack(5, true);
        weatherFace.HorizontalAlignment = HorizontalAlignment.Center;
        weatherFace.Children.Add(Ui.Glyph("\uE753", 20, Ui.Light ? "#987122" : "#E8CE8A"));
        weatherFace.Children.Add(value);
        face.Children.Add(weatherFace);
        stack.Children.Add(face);
        stack.Children.Add(caption);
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
        return tiles.Tile(stack, d.Name, openPanel, d.Width);
    }

    async Task RefreshWeatherAsync()
    {
        if (LaunchOptions.Current.ReviewFixtures)
            return;
        if (work.Closing || weatherBusy || settings.WeatherLocation == null)
            return;
        var requestedPlace = settings.WeatherLocation;
        weatherBusy = true;
        lastWeatherPoll = DateTimeOffset.Now;
        try
        {
            var reading = await new OpenMeteoWeather().FetchAsync(requestedPlace, work.Lifetime);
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
        work.Refresh();
        if (panels.IsPageVisible(PageIds.Weather))
            OpenPanel();
    }

    public void OpenPanel()
    {
        var body = Ui.Stack(12);
        if (weather != null && settings.WeatherLocation != null)
        {
            var summary = Ui.Stack(6);
            summary.Children.Add(Ui.Text($"{weather.Temperature:0}°", 54, bold: true));
            summary.Children.Add(Ui.Text(weather.Description, 18));
            if (weather.Low.HasValue && weather.High.HasValue)
                summary.Children.Add(
                    Ui.Text($"Máx. {weather.High:0}° · Mín. {weather.Low:0}°", 13, Ui.MutedColor)
                );
            summary.Children.Add(
                Ui.Text(
                    $"{settings.WeatherLocation.Name}\nLectura: {weather.UpdatedAt.LocalDateTime:dd/MM HH:mm}"
                        + (
                            DateTimeOffset.Now - weather.UpdatedAt > TimeSpan.FromMinutes(30)
                                ? " · Datos anteriores"
                                : ""
                        ),
                    11,
                    Ui.MutedColor
                )
            );
            foreach (var item in summary.Children.OfType<TextBlock>())
                item.TextAlignment = Microsoft.UI.Xaml.TextAlignment.Center;
            body.Children.Add(Ui.Card(summary));
        }
        else
            body.Children.Add(
                Ui.Text(
                    settings.WeatherLocation == null
                        ? "Elige la ciudad cuyo tiempo quieres ver."
                        : "Consulta el tiempo de " + settings.WeatherLocation.Name + ".",
                    14
                )
            );
        if (weatherError != null)
            body.Children.Add(Ui.Text(weatherError, 12, Ui.MutedColor));
        if (settings.WeatherLocation != null)
        {
            var refresh = Ui.Button(
                weatherBusy ? "Consultando…" : "Actualizar tiempo",
                "Actualizar tiempo",
                () =>
                {
                    _ = RefreshWeatherAsync();
                    OpenPanel();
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
                    work.Refresh();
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
        panels.ShowPage(PageIds.Weather, "El tiempo", "TU CIUDAD · OPEN-METEO", body);
    }
}
