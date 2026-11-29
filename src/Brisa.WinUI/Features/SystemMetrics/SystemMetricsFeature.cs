using System.Diagnostics;
using System.Globalization;
using System.IO;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace Brisa.WinUI;

using static Brisa.WinUI.MetricTiles;

internal sealed class SystemMetricsFeature(
    IDockSettings preferences,
    IDockPanels panels,
    IDockWork work,
    IDockWindow windowServices,
    IDockTiles tiles,
    SystemStats stats,
    TimeProvider time
)
{
    readonly LocalMetrics localMetrics = new(time);
    DockSettings settings => preferences.Settings;

    public void RegisterPeriodicWork(PeriodicWork periodic) =>
        periodic.Register(DockTickSlot.Metrics, Read);

    public SystemWidget CreateSystemWidget() => new(tiles, stats, ShowSystem);

    void Read()
    {
        bool showSystem =
            work.IsWidgetActive(WidgetIds.System)
            || work.IsWidgetActive(WidgetIds.Cpu)
            || work.IsWidgetActive(WidgetIds.Ram)
            || panels.IsPageVisible(PageIds.System);
        bool showBattery =
            work.IsWidgetActive(WidgetIds.Battery) || panels.IsPageVisible(PageIds.Battery);
        stats.Read(showSystem, showBattery);
        if (work.IsWidgetActive(WidgetIds.Network) || panels.IsPageVisible(PageIds.Network))
            localMetrics.ReadNetwork();
    }

    static void SetText(TextBlock text, string value)
    {
        if (text.Text != value)
            text.Text = value;
    }

    static void SetVisible(UIElement element, bool visible)
    {
        var next = visible ? Visibility.Visible : Visibility.Collapsed;
        if (element.Visibility != next)
            element.Visibility = next;
    }

    static string Percent(double value) => $"{MeterMotion.Whole(value)} %";

    #region Storage

    // The selected drive is read off the UI thread (a sleeping disk or a dead network share can
    // block for seconds) and cached for 15 seconds; tiles and the panel read only the cache.
    static readonly TimeSpan StorageInterval = TimeSpan.FromSeconds(15);
    DiskReading? storageReading;
    string? storageSelection;
    long storageStamp;
    bool storageLoaded;
    bool storageBusy;

    string SelectedDrive =>
        settings.StorageDrive ?? System.IO.Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";

    /// <summary>The cached reading of the selected drive; null when it is not available.</summary>
    DiskReading? StorageReading =>
        storageSelection == settings.StorageDrive ? storageReading : null;

    /// <summary>Whether the selected drive has been read at least once.</summary>
    bool StorageKnown => storageLoaded && storageSelection == settings.StorageDrive;

    void RequestStorage(bool force = false)
    {
        string? selection = settings.StorageDrive;
        bool fresh =
            storageStamp != 0
            && storageSelection == selection
            && Stopwatch.GetElapsedTime(storageStamp) < StorageInterval;
        if (storageBusy || (fresh && !force))
            return;
        storageBusy = true;
        work.RunBackground("storage-reading", async token =>
        {
            try
            {
                var reading = await Task.Run(() => LocalMetrics.Drive(selection), token);
                if (settings.StorageDrive == selection)
                {
                    storageReading = reading;
                    storageSelection = selection;
                    storageStamp = Stopwatch.GetTimestamp();
                    storageLoaded = true;
                }
            }
            finally
            {
                storageBusy = false;
            }
            if (token.IsCancellationRequested)
                return;
            work.RefreshWidget(WidgetIds.Storage);
            panels.RefreshLivePage(PageIds.Storage);
        });
    }

    static string DriveLabel(string name) => name.TrimEnd('\\');

    public void ShowStorage()
    {
        var body = Ui.Stack(12);
        string saved = SelectedDrive;
        var value = Ui.Text("", 38, bold: true);
        value.TextAlignment = TextAlignment.Center;
        var detail = Ui.Text("", 13, Ui.MutedColor);
        detail.TextAlignment = TextAlignment.Center;
        var meter = new QuotaMeter(0, 7, Ui.MetricAccent);
        var content = Ui.Stack(10);
        content.Children.Add(value);
        content.Children.Add(detail);
        content.Children.Add(meter);
        var open = Ui.Button("Abrir unidad", "Abrir unidad seleccionada", () =>
        {
            if (StorageReading is { } reading)
                windowServices.Launch(reading.Name);
        });
        void Update()
        {
            RequestStorage();
            var reading = StorageReading;
            if (reading == null)
            {
                SetText(value, StorageKnown ? "Sin unidad" : "…");
                SetText(
                    detail,
                    StorageKnown
                        ? "La unidad seleccionada no está disponible."
                        : "Leyendo la unidad…"
                );
                SetVisible(meter, false);
                open.IsEnabled = false;
                return;
            }
            double used = MetricLevels.UsedPercent(reading.TotalSize, reading.AvailableFreeSpace);
            bool low = MetricLevels.IsLowOnSpace(reading.TotalSize, reading.AvailableFreeSpace);
            SetText(value, ByteFormat.Size(reading.AvailableFreeSpace, Ui.Spanish));
            SetText(
                detail,
                "disponibles de "
                    + ByteFormat.Size(reading.TotalSize, Ui.Spanish)
                    + " · "
                    + Percent(used)
                    + " usado"
                    + (low ? "\nQueda poco espacio libre" : "")
            );
            SetVisible(meter, true);
            meter.Set(used, low ? Ui.Palette.MetricWarning : Ui.MetricAccent);
            open.IsEnabled = true;
        }
        IReadOnlyList<DriveChoice> choices = DriveChoices.Merge([], saved);
        RadioCards picker = null!;
        picker = new RadioCards(2, index => Choose(index));
        var searching = Ui.Status(11);
        searching.Text = "Buscando unidades…";
        void Choose(int index)
        {
            if (index < 0 || index >= choices.Count)
                return;
            picker.Select(index);
            string drive = choices[index].Root;
            if (string.Equals(drive, SelectedDrive, StringComparison.OrdinalIgnoreCase))
                return;
            settings.StorageDrive = drive;
            preferences.Save();
            RequestStorage(force: true);
            Update();
        }
        void Fill(IReadOnlyList<DriveChoice> next)
        {
            bool focused = picker.Cards.Any(card => card.FocusState != FocusState.Unfocused);
            choices = next;
            picker.Set([.. next.Select(DriveCard)], DriveChoices.IndexOf(next, SelectedDrive));
            if (focused && picker.Selected is { } selected)
                Ui.FocusSoon(selected);
        }
        // Until the drives are listed, the saved drive is the only card.
        Fill(choices);
        var drives = Ui.Stack(6);
        drives.Children.Add(Ui.Text("UNIDAD", 11, Ui.MutedColor, true));
        drives.Children.Add(picker.View);
        drives.Children.Add(searching);
        body.Children.Add(drives);
        body.Children.Add(Ui.Card(content));
        body.Children.Add(open);
        body.Children.Add(
            Ui.Text(
                "Lectura local cada 15 segundos mientras se usa el widget. Las unidades desconectadas se muestran como no disponibles.",
                11,
                Ui.MutedColor
            )
        );
        Update();
        panels.ShowPage(
            PageIds.Storage,
            "Un poco de espacio",
            "ALMACENAMIENTO · EN DIRECTO",
            body,
            initialFocus: picker.Selected ?? picker.Cards.FirstOrDefault()
        );
        panels.SetLivePanelUpdate(Update);
        // Listing drives touches every drive (and network share); do it off the UI thread.
        work.RunBackground("storage-drives", async token =>
        {
            var ready = await Task.Run(LocalMetrics.ReadyDriveDetails, token);
            if (token.IsCancellationRequested || !panels.IsPageVisible(PageIds.Storage))
                return;
            searching.Text = "";
            Fill(DriveChoices.Merge(ready, SelectedDrive));
        });
    }

    /// <summary>
    /// One drive card: letter and volume label, free of total space and a thin usage meter
    /// that turns to the warning color, with a written warning, when space runs low.
    /// </summary>
    static (UIElement, UIElement?, Func<bool, string>) DriveCard(DriveChoice drive)
    {
        var layout = new Grid { ColumnSpacing = 8 };
        layout.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        layout.ColumnDefinitions.Add(new());
        var glyph = Ui.Glyph("\uEDA2", 18, drive.Available ? Ui.MutedColor : Ui.Palette.Muted);
        glyph.VerticalAlignment = VerticalAlignment.Top;
        glyph.Margin = new Thickness(0, 2, 0, 0);
        layout.Children.Add(glyph);
        var text = Ui.Stack(3);
        Grid.SetColumn(text, 1);
        layout.Children.Add(text);
        var check = Ui.Glyph("\uE73E", 13, Ui.Palette.EditingAccent);
        check.HorizontalAlignment = HorizontalAlignment.Right;
        check.VerticalAlignment = VerticalAlignment.Center;
        // The check shares the heading row, so the space line keeps the card's full width.
        var top = new Grid();
        top.Children.Add(Ui.Text(drive.Letter, 14, bold: true));
        top.Children.Add(check);
        text.Children.Add(top);
        string label = drive.Available
            ? (drive.Label.Length > 0 ? drive.Label : "Disco local")
            : "(no disponible)";
        var name = Ui.Text(label, 11, Ui.MutedColor);
        name.TextWrapping = TextWrapping.NoWrap;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        text.Children.Add(name);
        string space = "";
        bool low = false;
        if (drive.Available)
        {
            double used = MetricLevels.UsedPercent(drive.Total, drive.Free);
            low = MetricLevels.IsLowOnSpace(drive.Total, drive.Free);
            space =
                ByteFormat.Size(drive.Free, Ui.Spanish)
                + " libres de "
                + ByteFormat.Size(drive.Total, Ui.Spanish);
            var free = Ui.Text(space, 11, Ui.MutedColor);
            free.TextWrapping = TextWrapping.NoWrap;
            free.TextTrimming = TextTrimming.CharacterEllipsis;
            text.Children.Add(free);
            var meter = new QuotaMeter(0, 4, Ui.MetricAccent)
            {
                Margin = new Thickness(0, 3, 0, 0),
            };
            // A list entry: it appears at its value instead of filling.
            meter.Set(used, low ? Ui.Palette.MetricWarning : Ui.MetricAccent, animate: false);
            text.Children.Add(meter);
            if (low)
                text.Children.Add(Ui.Text("Poco espacio", 11, Ui.Palette.MetricWarning));
        }
        else
            layout.Opacity = .7;
        string description = string.Join(
            ", ",
            new[] { drive.Letter, label, space, low ? "poco espacio" : "" }.Where(part =>
                part.Length > 0
            )
        );
        return (layout, check, selected => description + (selected ? ", seleccionada" : ""));
    }

    public (FrameworkElement, Action?) BuildStorageTile(Action open)
    {
        var d = Definition(WidgetIds.Storage);
        var content = new CaptionedTile(d, spacedCaption: false);
        content.Face.Children.Add(content.Value);
        var progress = content.AddProgress(d.Width - 24, Ui.MetricAccent);
        var tile = tiles.Tile(content.Body, d.Name, open, d.Width);
        var description = new TileDescription(tile);
        void Update()
        {
            RequestStorage();
            var drive = StorageReading;
            string label = DriveLabel(drive?.Name ?? SelectedDrive);
            if (drive == null)
            {
                SetText(content.Value, StorageKnown ? "—" : "…");
                SetText(content.Caption, StorageKnown ? "SIN UNIDAD" : "LIBRES · " + label);
                SetVisible(progress, false);
                description.Set(
                    StorageKnown
                        ? $"Almacenamiento · {label} no disponible"
                        : $"Almacenamiento · leyendo {label}"
                );
                return;
            }
            string free = ByteFormat.Size(drive.AvailableFreeSpace, Ui.Spanish);
            double used = MetricLevels.UsedPercent(drive.TotalSize, drive.AvailableFreeSpace);
            bool low = MetricLevels.IsLowOnSpace(drive.TotalSize, drive.AvailableFreeSpace);
            SetText(content.Value, free);
            SetText(content.Caption, "LIBRES · " + label);
            SetVisible(progress, true);
            progress.Set(used, low ? Ui.Palette.MetricWarning : Ui.MetricAccent);
            description.Set(
                $"Almacenamiento {label} · {free} libres de {ByteFormat.Size(drive.TotalSize, Ui.Spanish)}, {Percent(used)} usado"
                    + (low ? ", poco espacio" : "")
            );
        }
        return (tile, Update);
    }

    #endregion

    #region Network

    public void ShowNetwork()
    {
        var body = Ui.Stack(12);
        var down = Ui.Text("", 30, bold: true);
        var up = Ui.Text("", 30, bold: true);
        Border Speed(TextBlock value, string label)
        {
            value.TextAlignment = TextAlignment.Center;
            var content = Ui.Stack(5);
            content.Children.Add(value);
            var caption = Ui.Text(label, 12, Ui.MutedColor);
            caption.TextAlignment = TextAlignment.Center;
            content.Children.Add(caption);
            return Ui.Card(content);
        }
        var offline = Ui.Text(
            "Sin red: no hay ninguna conexión activa. Las velocidades se mostrarán al conectarte.",
            13
        );
        body.Children.Add(offline);
        body.Children.Add(Speed(down, "Descarga"));
        body.Children.Add(Speed(up, "Subida"));
        body.Children.Add(
            Ui.Text(
                "Suma de interfaces activas, excluyendo loopback y túneles. Adaptadores virtuales pueden contar el mismo tráfico más de una vez.",
                12,
                Ui.MutedColor
            )
        );
        body.Children.Add(
            Ui.Button("Ajustes de red", "Abrir ajustes de red", () =>
                windowServices.Launch("ms-settings:network-status")
            )
        );
        void Update()
        {
            bool none = localMetrics.Offline;
            SetVisible(offline, none);
            SetText(down, none ? "—" : "↓ " + ByteFormat.Rate(localMetrics.Download, Ui.Spanish));
            SetText(up, none ? "—" : "↑ " + ByteFormat.Rate(localMetrics.Upload, Ui.Spanish));
        }
        Update();
        panels.ShowPage(PageIds.Network, "En movimiento", "RED · EN DIRECTO", body);
        panels.SetLivePanelUpdate(Update);
    }

    public (FrameworkElement, Action?) BuildNetworkTile(Action open)
    {
        const double GraphWidth = 95;
        const double GraphHeight = 10;
        var d = Definition(WidgetIds.Network);
        var content = new CaptionedTile(d, spacedCaption: false);
        var value = content.Value;
        value.FontSize = 12;
        value.VerticalAlignment = VerticalAlignment.Top;
        value.Margin = new Thickness(0, 4, 0, 0);
        content.Face.Children.Add(value);
        var graph = new Grid
        {
            Width = GraphWidth,
            Height = GraphHeight,
            VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        graph.Children.Add(
            new Line
            {
                X1 = 0,
                X2 = GraphWidth,
                Y1 = GraphHeight - .5,
                Y2 = GraphHeight - .5,
                Stroke = Ui.MeterTrack(),
                StrokeThickness = 1,
            }
        );
        var line = new Polyline
        {
            Stroke = Ui.MeterInk(Ui.MetricAccent),
            StrokeThickness = 1.3,
            StrokeLineJoin = PenLineJoin.Round,
        };
        graph.Children.Add(line);
        content.Face.Children.Add(graph);
        var tile = tiles.Tile(content.Body, d.Name, open, d.Width);
        var description = new TileDescription(tile);
        int drawnCount = -1;
        double drawnLatest = double.NaN;
        void Update()
        {
            if (localMetrics.Offline)
            {
                SetText(value, "—");
                SetText(content.Caption, "SIN RED");
                SetVisible(graph, false);
                description.Set("Red · sin conexión");
                return;
            }
            string downText = "↓ " + ByteFormat.Rate(localMetrics.Download, Ui.Spanish);
            string upText = "↑ " + ByteFormat.Rate(localMetrics.Upload, Ui.Spanish);
            SetText(value, downText);
            SetText(content.Caption, upText);
            SetVisible(graph, true);
            description.Set($"Red {downText} {upText}");
            var history = localMetrics.History;
            if (history.Count == drawnCount && history.Latest == drawnLatest)
                return;
            drawnCount = history.Count;
            drawnLatest = history.Latest;
            var points = new PointCollection();
            // Keep the stroke inside the box: draw between 1 px and the baseline.
            foreach (var (x, y) in history.Points(GraphWidth, GraphHeight - 2))
                points.Add(new Point(x, y + 1));
            line.Points = points;
        }
        return (tile, Update);
    }

    #endregion

    #region System

    static string MetricInk(double? percent) =>
        MetricLevels.IsHighUse(percent) ? Ui.Palette.MetricWarning : Ui.MetricAccent;

    public void ShowSystem()
    {
        stats.ReadSystem();
        var body = Ui.Stack(12);
        body.Children.Add(Ui.Text(stats.ProcessorName, 15, bold: true));
        body.Children.Add(
            Ui.Text(
                $"{Environment.ProcessorCount} procesadores lógicos disponibles · {Environment.Is64BitOperatingSystem switch { true => "64", false => "32" }} bits",
                11,
                Ui.MutedColor
            )
        );
        // The processor and memory cards share one layout: reading, label, meter.
        (TextBlock Value, TextBlock Label, QuotaMeter Meter) Card(string label)
        {
            var stack = Ui.Stack(6);
            var value = Ui.Text("", 34, bold: true);
            var caption = Ui.Text(label, 12, Ui.MutedColor);
            var meter = new QuotaMeter(0, 5, Ui.MetricAccent);
            stack.Children.Add(value);
            stack.Children.Add(caption);
            stack.Children.Add(meter);
            body.Children.Add(Ui.Card(stack));
            return (value, caption, meter);
        }
        var cpu = Card("Uso del procesador");
        var ram = Card("");
        var uptime = Ui.Text("", 11, Ui.MutedColor);
        body.Children.Add(uptime);
        void Update()
        {
            if (stats.Cpu is { } load)
            {
                SetText(cpu.Value, Percent(load));
                cpu.Meter.Set(load, MetricInk(load), animate: false);
            }
            else
                SetText(cpu.Value, "—");
            SetText(ram.Value, Percent(stats.MemoryPercent));
            SetText(
                ram.Label,
                string.Format(
                    Ui.Spanish,
                    "Memoria · {0:0.0} de {1:0.0} GB en uso",
                    stats.UsedGb,
                    stats.TotalGb
                )
            );
            ram.Meter.Set(stats.MemoryPercent, MetricInk(stats.MemoryPercent), animate: false);
            var up = TimeSpan.FromMilliseconds(Environment.TickCount64);
            SetText(
                uptime,
                $"Tiempo encendido: {(int)up.TotalDays} d {up.Hours} h {up.Minutes} min"
            );
        }
        Update();
        body.Children.Add(
            Ui.Button("Administrador de tareas", "Abrir Administrador de tareas", () =>
                windowServices.Launch("taskmgr.exe")
            )
        );
        panels.ShowPage(PageIds.System, "El pulso de tu PC", "CPU Y MEMORIA · EN DIRECTO", body);
        panels.SetLivePanelUpdate(Update);
    }

    (FrameworkElement, Action?) BuildRingTile(
        string id,
        Action open,
        Func<double?> read,
        Func<int, string> describe,
        string waiting
    )
    {
        var d = Definition(id);
        var content = new CaptionedTile(d, spacedCaption: false);
        var ring = content.AddRing(Ui.MetricAccent);
        var tile = tiles.Tile(content.Body, d.Name, open, d.Width);
        tile.Padding = new Thickness(3);
        var description = new TileDescription(tile);
        void Update()
        {
            if (read() is not { } percent)
            {
                SetText(content.Value, "—");
                description.Set(waiting);
                return;
            }
            ring.Set(percent, MetricInk(percent));
            SetText(content.Value, ring.Value.ToString(CultureInfo.InvariantCulture));
            description.Set(describe(ring.Value));
        }
        return (tile, Update);
    }

    public (FrameworkElement, Action?) BuildCpuTile(Action open) =>
        BuildRingTile(
            WidgetIds.Cpu,
            open,
            () => stats.Cpu,
            value => $"CPU {value} %",
            "CPU · midiendo"
        );

    public (FrameworkElement, Action?) BuildRamTile(Action open) =>
        BuildRingTile(
            WidgetIds.Ram,
            open,
            () => stats.TotalGb > 0 ? stats.MemoryPercent : null,
            value =>
                string.Format(
                    Ui.Spanish,
                    "RAM {0} %, {1:0.0} de {2:0.0} GB",
                    value,
                    stats.UsedGb,
                    stats.TotalGb
                ),
            "RAM · midiendo"
        );

    #endregion

    #region Battery

    string BatterySource() =>
        MetricLevels.Battery(stats.PowerAvailable, stats.Battery) switch
        {
            BatteryState.Unreadable => "No se pudo consultar el estado de energía.",
            BatteryState.NoBattery => "Este equipo no tiene batería; funciona con la corriente.",
            // While charging, the detail line below says "Cargando".
            _ => stats.Plugged || stats.Charging
                ? "Conectado a la corriente"
                : "Funcionando con batería",
        };

    public void ShowBattery()
    {
        stats.ReadBattery();
        var body = Ui.Stack(14);
        var level = Ui.Text("", 42, bold: true);
        var source = Ui.Text("", 14, Ui.MutedColor);
        var bar = new QuotaMeter(stats.Battery ?? 0, 5, Ui.Accent);
        body.Children.Add(level);
        body.Children.Add(source);
        body.Children.Add(bar);
        var batteryDetail = Ui.Status();
        body.Children.Add(batteryDetail);
        void Update()
        {
            var state = MetricLevels.Battery(stats.PowerAvailable, stats.Battery);
            SetText(
                level,
                state switch
                {
                    BatteryState.Level => $"{stats.Battery} %",
                    BatteryState.NoBattery => "Sin batería",
                    _ => "Sin lectura",
                }
            );
            SetText(source, BatterySource());
            SetVisible(bar, state == BatteryState.Level);
            bar.Set(
                stats.Battery ?? 0,
                MetricLevels.IsBatteryLow(stats.Battery) ? Ui.Palette.BatteryLow : Ui.Accent
            );
            var lines = new List<string>();
            if (state == BatteryState.Level)
            {
                if (stats.BatterySaver)
                    lines.Add("Ahorro de batería activado");
                if (stats.BatteryRemaining is { } remaining)
                    lines.Add(
                        $"Autonomía estimada por Windows: {(int)remaining.TotalHours} h {remaining.Minutes} min"
                    );
                else if (stats.Charging)
                    lines.Add("Cargando · estimación no disponible");
                else if (!stats.Plugged)
                    lines.Add("Windows no facilita una estimación de autonomía.");
            }
            SetText(batteryDetail, string.Join("\n", lines));
        }
        Update();
        body.Children.Add(
            Ui.Button("Ajustes de energía", "Abrir ajustes de energía", () =>
                windowServices.Launch("ms-settings:powersleep")
            )
        );
        panels.ShowPage(PageIds.Battery, "Tu energía", "ENERGÍA · EN DIRECTO", body);
        panels.SetLivePanelUpdate(Update);
    }

    public (FrameworkElement, Action?) BuildBatteryTile(Action open)
    {
        var d = Definition(WidgetIds.Battery);
        var content = new CaptionedTile(d, spacedCaption: true);
        var reading = Ui.Stack(2, true);
        reading.HorizontalAlignment = HorizontalAlignment.Center;
        reading.VerticalAlignment = VerticalAlignment.Center;
        var bolt = Ui.Glyph("\uE945", 12, Ui.Accent);
        bolt.VerticalAlignment = VerticalAlignment.Center;
        bolt.Visibility = Visibility.Collapsed;
        reading.Children.Add(bolt);
        reading.Children.Add(content.Value);
        content.Face.Children.Add(reading);
        var progress = content.AddProgress(d.Width - 26, Ui.Accent);
        var tile = tiles.Tile(content.Body, d.Name, open, d.Width);
        var description = new TileDescription(tile);
        void Update()
        {
            var state = MetricLevels.Battery(stats.PowerAvailable, stats.Battery);
            if (state != BatteryState.Level)
            {
                SetText(content.Value, "—");
                SetText(
                    content.Caption,
                    state == BatteryState.NoBattery ? "SIN BATERÍA" : "SIN LECTURA"
                );
                SetVisible(bolt, false);
                SetVisible(progress, false);
                description.Set(
                    state == BatteryState.NoBattery
                        ? "Sin batería · funciona con la corriente"
                        : "Energía · estado no disponible"
                );
                return;
            }
            byte percent = stats.Battery!.Value;
            bool low = MetricLevels.IsBatteryLow(percent);
            SetText(content.Value, $"{percent}%");
            SetText(
                content.Caption,
                stats.Charging ? "CARGANDO"
                    : stats.Plugged ? "CORRIENTE"
                    : "BATERÍA"
            );
            SetVisible(bolt, stats.Charging);
            SetVisible(progress, true);
            progress.Set(percent, low ? Ui.Palette.BatteryLow : Ui.Accent);
            description.Set(
                $"Batería {percent} %"
                    + (
                        stats.Charging ? ", cargando"
                        : stats.Plugged ? ", conectada a la corriente"
                        : low ? ", baja"
                        : ""
                    )
            );
        }
        return (tile, Update);
    }

    #endregion

    #region Recycle bin

    // The bin is queried off the UI thread (SHQueryRecycleBin walks every drive's bin and can
    // take a while with many items) and cached; the tile and the panel read only the cache.
    static readonly TimeSpan RecycleInterval = TimeSpan.FromSeconds(15);
    (long Items, long Bytes)? recycleReading;
    long recycleStamp;
    bool recycleLoaded;
    bool recycleBusy;
    bool recycleEmptying;
    string recycleStatus = "";

    void RequestRecycleBin(bool force = false)
    {
        bool fresh = recycleStamp != 0 && Stopwatch.GetElapsedTime(recycleStamp) < RecycleInterval;
        if (recycleBusy || (fresh && !force))
            return;
        recycleBusy = true;
        work.RunBackground("recycle-bin-reading", async token =>
        {
            try
            {
                recycleReading = await Task.Run(DesktopUtilities.RecycleBin, token);
                recycleStamp = Stopwatch.GetTimestamp();
                recycleLoaded = true;
            }
            finally
            {
                recycleBusy = false;
            }
            if (token.IsCancellationRequested)
                return;
            work.RefreshWidget(WidgetIds.RecycleBin);
            panels.RefreshLivePage(PageIds.RecycleBin);
        });
    }

    /// <summary>
    /// Empties the bin on its own STA thread (Windows shows its confirmation there), then reads
    /// it again. Cancelling the confirmation or a failure leaves a neutral line, not an error.
    /// </summary>
    void EmptyRecycleBin()
    {
        if (recycleEmptying || recycleReading is not { Items: > 0 })
            return;
        recycleEmptying = true;
        recycleStatus = "";
        panels.RefreshLivePage(PageIds.RecycleBin);
        nint owner = windowServices.WindowHandle;
        work.RunBackground("recycle-bin-empty", async token =>
        {
            int result;
            try
            {
                result = await DesktopUtilities.EmptyBin(owner);
            }
            finally
            {
                recycleEmptying = false;
            }
            recycleStatus = result == 0 ? "" : "La papelera no se ha vaciado.";
            if (token.IsCancellationRequested)
                return;
            RequestRecycleBin(force: true);
            panels.RefreshLivePage(PageIds.RecycleBin);
        });
    }

    public void ShowRecycleBin()
    {
        RequestRecycleBin(force: true);
        recycleStatus = "";
        var body = Ui.Stack(12);
        var count = Ui.Text("…", 30, bold: true);
        var size = Ui.Text("", 14, Ui.MutedColor);
        var status = Ui.Status();
        var open = Ui.Button(
            "Abrir papelera",
            "Abrir papelera de Windows",
            () => windowServices.Launch("shell:RecycleBinFolder"),
            accent: true
        );
        var empty = Ui.Button(
            "Vaciar…",
            "Vaciar papelera con confirmación de Windows",
            EmptyRecycleBin
        );
        var note = Ui.Text(
            "Windows pedirá confirmación antes de vaciar la papelera.",
            12,
            Ui.MutedColor
        );
        body.Children.Add(count);
        body.Children.Add(size);
        body.Children.Add(status);
        body.Children.Add(open);
        body.Children.Add(empty);
        body.Children.Add(note);
        void Update()
        {
            RequestRecycleBin();
            var reading = recycleReading;
            long items = reading?.Items ?? 0;
            SetText(
                count,
                !recycleLoaded ? "…"
                    : reading == null ? "Papelera"
                    : items == 0 ? "Vacía"
                    : CoreText.RecycleItems(items, Ui.Spanish)
            );
            SetText(
                size,
                !recycleLoaded ? "Leyendo la papelera…"
                    : reading == null ? "No se ha podido leer la papelera."
                    : items == 0 ? "La papelera está vacía."
                    : ByteFormat.Size(reading.Value.Bytes, Ui.Spanish) + " ocupados"
            );
            SetText(
                status,
                recycleEmptying ? "Esperando la confirmación de Windows…" : recycleStatus
            );
            SetVisible(status, status.Text.Length > 0);
            bool canEmpty = items > 0 && !recycleEmptying;
            if (empty.IsEnabled != canEmpty)
                empty.IsEnabled = canEmpty;
            if (empty.Content is TextBlock label)
                SetText(
                    label,
                    items > 0 ? $"Vaciar ({items.ToString("N0", Ui.Spanish)})…" : "Vaciar…"
                );
            SetVisible(note, items > 0);
        }
        panels.ShowLivePage(new(PageIds.RecycleBin, "La papelera", "WINDOWS", body, Update));
    }

    public (FrameworkElement, Action?) BuildRecycleBinTile(Action open)
    {
        var d = Definition(WidgetIds.RecycleBin);
        var content = new CaptionedTile(d, spacedCaption: false);
        var glyph = Ui.Glyph(d.Glyph, 23);
        content.Face.Children.Add(glyph);
        var tile = tiles.Tile(content.Body, d.Name, open, d.Width);
        var description = new TileDescription(tile);
        long? shown = null;
        void Update()
        {
            RequestRecycleBin();
            if (!recycleLoaded)
                return;
            if (recycleReading is not { } reading)
            {
                SetText(content.Caption, "PAPELERA");
                glyph.Opacity = 1;
                description.Set("Papelera · no se ha podido leer");
                shown = null;
                return;
            }
            description.Set(CoreText.RecycleDescription(reading.Items, reading.Bytes, Ui.Spanish));
            if (shown == reading.Items)
                return;
            bool changed = shown != null;
            shown = reading.Items;
            SetText(content.Caption, CoreText.RecycleCaption(reading.Items, Ui.Spanish));
            // An empty bin reads quieter; the caption says "VACÍA", so colour is not the only cue.
            glyph.Opacity = reading.Items == 0 ? .55 : 1;
            if (changed)
                Ui.Crossfade(content.Caption, 120);
        }
        return (tile, Update);
    }

    #endregion
}
