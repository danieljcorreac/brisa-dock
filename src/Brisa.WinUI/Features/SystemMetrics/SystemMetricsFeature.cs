using System.Diagnostics;
using System.Globalization;
using System.IO;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.System;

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

    DiskReading? storageReading;
    string? storageSelection;
    long storageStamp;

    DiskReading? ReadStorage()
    {
        if (
            storageStamp == 0
            || storageSelection != settings.StorageDrive
            || Stopwatch.GetElapsedTime(storageStamp) >= TimeSpan.FromSeconds(15)
        )
        {
            storageSelection = settings.StorageDrive;
            storageReading = LocalMetrics.Drive(storageSelection);
            storageStamp = Stopwatch.GetTimestamp();
        }
        return storageReading;
    }

    public void ShowStorage()
    {
        var body = Ui.Stack(12);
        var available = DriveInfo
            .GetDrives()
            .Where(d =>
            {
                try
                {
                    return d.IsReady;
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    BackgroundDiagnostics.Record("drive-readiness", error);
                    return false;
                }
            })
            .ToArray();
        var select = new ComboBox
        {
            Header = "Unidad",
            ItemsSource = available.Select(d => d.Name).ToArray(),
            SelectedItem = settings.StorageDrive
                ?? System.IO.Path.GetPathRoot(Environment.SystemDirectory),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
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
            var reading = ReadStorage();
            if (reading != null)
                windowServices.Launch(reading.Name);
        });
        void Update()
        {
            var reading = ReadStorage();
            value.Text =
                reading == null
                    ? "Sin unidad"
                    : ByteFormat.Size(reading.AvailableFreeSpace, Ui.Spanish);
            detail.Text =
                reading == null
                    ? "La unidad seleccionada ya no está disponible."
                    : "disponibles de " + ByteFormat.Size(reading.TotalSize, Ui.Spanish);
            meter.Visibility = reading == null ? Visibility.Collapsed : Visibility.Visible;
            meter.Set(
                reading == null
                    ? 0
                    : (reading.TotalSize - reading.AvailableFreeSpace)
                        * 100d
                        / Math.Max(1, reading.TotalSize),
                Ui.MetricAccent
            );
            open.IsEnabled = reading != null;
        }
        select.SelectionChanged += (_, _) =>
        {
            if (select.SelectedItem is string drive)
            {
                settings.StorageDrive = drive;
                preferences.Save();
                Update();
            }
        };
        body.Children.Add(select);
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
        panels.ShowPage(PageIds.Storage, "Un poco de espacio", "ALMACENAMIENTO · EN DIRECTO", body);
        panels.SetLivePanelUpdate(Update);
    }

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
            down.Text = "↓ " + ByteFormat.Rate(localMetrics.Download, Ui.Spanish);
            up.Text = "↑ " + ByteFormat.Rate(localMetrics.Upload, Ui.Spanish);
        }
        Update();
        panels.ShowPage(PageIds.Network, "En movimiento", "RED · EN DIRECTO", body);
        panels.SetLivePanelUpdate(Update);
    }

    public void ShowRecycleBin()
    {
        var body = Ui.Stack(12);
        var info = DesktopUtilities.RecycleBin();
        body.Children.Add(
            Ui.Text(info.HasValue ? $"{info.Value.Items} elementos" : "Papelera", 30, bold: true)
        );
        if (info.HasValue)
            body.Children.Add(
                Ui.Text(ByteFormat.Size(info.Value.Bytes, Ui.Spanish), 14, Ui.MutedColor)
            );
        body.Children.Add(
            Ui.Button("Abrir papelera", "Abrir papelera de Windows", () =>
                windowServices.Launch("shell:RecycleBinFolder")
            )
        );
        body.Children.Add(Ui.Button("Vaciar…", "Vaciar papelera con confirmación de Windows", () =>
            {
                DesktopUtilities.EmptyBin(windowServices.WindowHandle);
                ShowRecycleBin();
            }));
        body.Children.Add(
            Ui.Text("Windows pedirá confirmación antes de vaciar la papelera.", 12, Ui.MutedColor)
        );
        panels.ShowPage(PageIds.RecycleBin, "La papelera", "WINDOWS", body);
    }

    public void ShowSystem()
    {
        stats.ReadSystem();
        var body = Ui.Stack(12);
        var info = Ui.Stack(6);
        body.Children.Add(Ui.Text(stats.ProcessorName, 15, bold: true));
        body.Children.Add(
            Ui.Text(
                $"{Environment.ProcessorCount} procesadores lógicos disponibles · {Environment.Is64BitOperatingSystem switch { true => "64", false => "32" }} bits",
                11,
                Ui.MutedColor
            )
        );
        var cpu = Ui.Text("", 46, Ui.Palette.ProcessorReading, true);
        info.Children.Add(cpu);
        info.Children.Add(Ui.Text("Uso del procesador", 12, Ui.MutedColor));
        var cpuBar = new QuotaMeter(stats.Cpu, 5, Ui.MetricAccent);
        info.Children.Add(cpuBar);
        body.Children.Add(Ui.Card(info));
        var memory = Ui.Stack(7);
        var ram = Ui.Text("", 23, bold: true);
        var detail = Ui.Text("", 13, Ui.MutedColor);
        var ramBar = new QuotaMeter(stats.MemoryPercent, 5, Ui.MetricAccent);
        memory.Children.Add(ram);
        memory.Children.Add(detail);
        memory.Children.Add(ramBar);
        body.Children.Add(Ui.Card(memory));
        var uptime = Ui.Text("", 11, Ui.MutedColor);
        body.Children.Add(uptime);
        void Update()
        {
            cpu.Text = $"{stats.Cpu:0}%";
            cpuBar.Set(stats.Cpu, Ui.MetricAccent);
            ram.Text = $"{stats.MemoryPercent:0}% de memoria";
            detail.Text = $"{stats.UsedGb:0.0} GB en uso de {stats.TotalGb:0.0} GB";
            ramBar.Set(stats.MemoryPercent, Ui.MetricAccent);
            var up = TimeSpan.FromMilliseconds(Environment.TickCount64);
            uptime.Text = $"Tiempo encendido: {(int)up.TotalDays} d {up.Hours} h {up.Minutes} min";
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
        var batteryDetail = Ui.Text("", 12, Ui.MutedColor);
        body.Children.Add(batteryDetail);
        void Update()
        {
            level.Text = stats.Battery is byte b ? $"{b}%" : "Sin lectura";
            source.Text =
                !stats.PowerAvailable ? "No se pudo consultar el estado de energía."
                : stats.Battery == null ? "Windows no informa de una batería disponible."
                : stats.Charging ? "Cargando"
                : stats.Plugged ? "Conectado a la corriente"
                : "Funcionando con batería";
            bar.Visibility = stats.Battery == null ? Visibility.Collapsed : Visibility.Visible;
            bar.Set(stats.Battery ?? 0, stats.Battery < 20 ? Ui.Palette.BatteryLow : Ui.Accent);
            batteryDetail.Text =
                stats.Battery == null
                    ? ""
                    : (
                        stats.BatterySaver
                            ? "Ahorro de batería activado"
                            : "Ahorro de batería desactivado"
                    )
                        + (
                            stats.BatteryRemaining is { } remaining
                                ? $"\nAutonomía estimada por Windows: {(int)remaining.TotalHours} h {remaining.Minutes} min"
                                : "\nWindows no facilita una estimación de autonomía."
                        );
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

    static void SetText(TextBlock text, string value)
    {
        if (text.Text != value)
            text.Text = value;
    }

    public (FrameworkElement, Action?) BuildCpuTile(Action open) =>
        BuildMetricTile(
            tiles,
            Definition(WidgetIds.Cpu),
            open,
            MetricShape.Ring,
            (value, caption, progress, graph, ring, bin, description) =>
            {
                ring!.Set(stats.Cpu);
                SetText(value, ring.Value.ToString(CultureInfo.InvariantCulture));
                description.Set($"CPU {ring.Value} %");
            }
        );

    public (FrameworkElement, Action?) BuildRamTile(Action open) =>
        BuildMetricTile(
            tiles,
            Definition(WidgetIds.Ram),
            open,
            MetricShape.Ring,
            (value, caption, progress, graph, ring, bin, description) =>
            {
                ring!.Set(stats.MemoryPercent);
                SetText(value, ring.Value.ToString(CultureInfo.InvariantCulture));
                description.Set(
                    string.Format(
                        Ui.Spanish,
                        "RAM {0} %, {1:0.0} de {2:0.0} GB",
                        ring.Value,
                        stats.UsedGb,
                        stats.TotalGb
                    )
                );
            }
        );

    public (FrameworkElement, Action?) BuildBatteryTile(Action open) =>
        BuildMetricTile(
            tiles,
            Definition(WidgetIds.Battery),
            open,
            MetricShape.Battery,
            (value, caption, progress, graph, ring, bin, description) =>
            {
                value.Text = stats.Battery is byte b ? $"{b}%" : "—";
                caption.Text =
                    stats.Charging ? "CARGANDO"
                    : stats.Plugged ? "CORRIENTE"
                    : "ENERGÍA";
                progress!.Visibility = stats.Battery.HasValue
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                progress.Set(
                    stats.Battery ?? 0,
                    stats.Battery < 20 ? Ui.Palette.BatteryLow : Ui.Accent
                );
            }
        );

    public (FrameworkElement, Action?) BuildStorageTile(Action open) =>
        BuildMetricTile(
            tiles,
            Definition(WidgetIds.Storage),
            open,
            MetricShape.Storage,
            (value, caption, progress, graph, ring, bin, description) =>
            {
                var drive = ReadStorage();
                value.Text =
                    drive == null ? "—" : ByteFormat.Size(drive.AvailableFreeSpace, Ui.Spanish);
                caption.Text =
                    drive == null ? "SIN UNIDAD" : "LIBRES · " + drive.Name.TrimEnd('\\');
                progress!.Visibility = drive == null ? Visibility.Collapsed : Visibility.Visible;
                progress.Set(
                    drive == null
                        ? 0
                        : (drive.TotalSize - drive.AvailableFreeSpace)
                            * 100d
                            / Math.Max(1, drive.TotalSize),
                    Ui.MetricAccent
                );
            }
        );

    public (FrameworkElement, Action?) BuildNetworkTile(Action open) =>
        BuildMetricTile(
            tiles,
            Definition(WidgetIds.Network),
            open,
            MetricShape.Network,
            (value, caption, progress, graph, ring, bin, description) =>
            {
                value.Text = "↓ " + ByteFormat.Rate(localMetrics.Download, Ui.Spanish);
                value.FontSize = 12;
                caption.Text = "↑ " + ByteFormat.Rate(localMetrics.Upload, Ui.Spanish);
                if (graph != null)
                {
                    var samples = localMetrics.DownloadHistory.ToArray();
                    double peak = Math.Max(1, samples.DefaultIfEmpty(1).Max());
                    var points = new PointCollection();
                    for (int i = 0; i < samples.Length; i++)
                        points.Add(
                            new Point(
                                i * 95d / Math.Max(1, samples.Length - 1),
                                8 - 7 * samples[i] / peak
                            )
                        );
                    graph.Points = points;
                }
            }
        );

    public (FrameworkElement, Action?) BuildRecycleBinTile(Action open) =>
        BuildMetricTile(
            tiles,
            Definition(WidgetIds.RecycleBin),
            open,
            MetricShape.RecycleBin,
            (value, caption, progress, graph, ring, bin, description) =>
            {
                caption.Text = bin.HasValue ? bin.Value.ToString("N0", Ui.Spanish) : "PAPELERA";
            }
        );
}
