using System.Runtime.InteropServices;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using static Brisa.WinUI.Audio;

namespace Brisa.WinUI;

internal sealed class SoundFeature(
    IDockPanels panels,
    IDockWindow windowServices,
    IDockTiles tiles,
    IDockWork work,
    TimeProvider time
) : IDockWidget
{
    readonly SoundTileReadings readings = new();
    string? soundOutput;
    Action? updateTile;

    public string Id => WidgetIds.Sound;

    // A read-only look at the default output, read on a background thread; changes made
    // elsewhere appear within 5 seconds and changes made from the panel reach the tile at once.
    public TimeSpan TickInterval => TimeSpan.FromSeconds(5);

    static string StepGlyph(VolumeStep? step) =>
        step switch
        {
            VolumeStep.Muted => "",
            VolumeStep.Silent => "",
            VolumeStep.Low => "",
            VolumeStep.Medium => "",
            VolumeStep.High => "",
            _ => "",
        };

    public FrameworkElement BuildTile(Action openPanel)
    {
        var d = MetricTiles.Definition(Id);
        var content = new CaptionedTile(d, spacedCaption: true);
        var glyph = Ui.Glyph(d.Glyph, 23);
        glyph.HorizontalAlignment = HorizontalAlignment.Center;
        content.Face.Children.Add(glyph);
        var tile = tiles.Tile(content.Body, d.Name, openPanel, d.Width);
        var description = new TileDescription(tile);
        // Shows the cached reading only; until the first background reading arrives the tile
        // keeps its neutral glyph and caption.
        void Show()
        {
            if (!readings.Known)
                return;
            var reading = readings.Current;
            string code = StepGlyph(reading?.Step);
            if (glyph.Glyph != code)
                glyph.Glyph = code;
            string caption =
                reading == null ? "SIN SALIDA"
                : reading.Value.Muted ? "SILENCIO"
                : "SONIDO";
            if (content.Caption.Text != caption)
                content.Caption.Text = caption;
            description.Set(
                reading is not { } value ? "Sonido · sin salida de audio"
                : value.Muted ? $"Sonido silenciado, volumen {value.Volume} %"
                : $"Sonido {value.Volume} %"
            );
        }
        updateTile = Show;
        Show();
        return tile;
    }

    public void OpenPanel() => RenderSoundMixer(false);

    // The tick never touches audio: it only starts a background read when none is in flight.
    public void Tick(DateTimeOffset now)
    {
        if (updateTile == null || readings.Tick() is not { } request)
            return;
        work.RunBackground("sound-reading", async token =>
        {
            SoundReading? value = null;
            bool completed = false;
            try
            {
                if (request.Delay > TimeSpan.Zero)
                    await Task.Delay(request.Delay, token);
                // The audio objects are created, used and released on this worker thread.
                value = await Task.Run(ReadDefaultOutput, token);
                completed = true;
            }
            finally
            {
                if (
                    readings.Complete(request.Ticket, value, completed)
                    && !token.IsCancellationRequested
                )
                    updateTile?.Invoke();
            }
        });
    }

    static SoundReading? ReadDefaultOutput()
    {
        try
        {
            var (volume, muted) = Read();
            return new SoundReading(volume, muted);
        }
        catch (Exception e) when (e is COMException or InvalidCastException)
        {
            return null;
        }
    }

    /// <summary>Shows a level the panel already read or set, if it belongs to the default output.</summary>
    void ReportPanelReading(bool defaultOutput, (int Volume, bool Muted) reading)
    {
        if (defaultOutput && readings.Report(new SoundReading(reading.Volume, reading.Muted)))
            updateTile?.Invoke();
    }

    public void Deactivate()
    {
        updateTile = null;
        readings.Restart();
    }

    public void Dispose() => Deactivate();

    static void SetText(TextBlock label, string value)
    {
        if (label.Text != value)
            label.Text = value;
    }

    static void FocusWhenLoaded(Control target)
    {
        void Focus(object sender, RoutedEventArgs e)
        {
            target.Loaded -= Focus;
            target.Focus(FocusState.Programmatic);
        }
        target.Loaded += Focus;
    }

    /// <summary>Volume card, output slider and mute button of one panel render.</summary>
    sealed class OutputControls
    {
        public required TextBlock Number { get; init; }
        public required TextBlock State { get; init; }
        public required Panel Reading { get; init; }
        public required Slider Slider { get; init; }
        public required Button Mute { get; init; }
        public bool? ShownMuted { get; set; }
        public bool Syncing { get; set; }
    }

    static void ShowOutput(OutputControls output, (int Volume, bool Muted) reading, bool slider)
    {
        SetText(output.Number, reading.Volume.ToString(Ui.Spanish));
        if (output.ShownMuted != reading.Muted)
        {
            bool animate = output.ShownMuted != null;
            output.ShownMuted = reading.Muted;
            SetText(output.State, reading.Muted ? "Silenciado" : "Sonido activo");
            output.Reading.Opacity = reading.Muted ? .45 : 1;
            if (output.Mute.Content is TextBlock label)
                SetText(label, reading.Muted ? "Activar sonido" : "Silenciar salida");
            string name = reading.Muted ? "Activar sonido de la salida" : "Silenciar la salida";
            AutomationProperties.SetName(output.Mute, name);
            ToolTipService.SetToolTip(output.Mute, name);
            if (animate)
                Ui.Crossfade(output.Number, 120);
        }
        if (slider && output.Slider.Value != reading.Volume)
        {
            output.Syncing = true;
            output.Slider.Value = reading.Volume;
            output.Syncing = false;
        }
    }

    void RenderSoundMixer(bool focusRefresh)
    {
        var body = Ui.Stack(12);
        var status = Ui.Status();
        AudioEndpoint? endpoint = null;
        IReadOnlyList<AudioOutput> outputs;
        AudioOutput? selected = null;
        try
        {
            outputs = Outputs();
            selected = outputs.FirstOrDefault(o => o.Id == soundOutput) ?? outputs.FirstOrDefault();
            if (selected != null)
                endpoint = AudioEndpoint.Open(selected.Id);
        }
        catch (Exception e) when (e is COMException or InvalidCastException)
        {
            outputs = [];
            endpoint?.Dispose();
            endpoint = null;
        }
        if (selected == null || endpoint == null)
        {
            RenderUnavailable(body, outputs.Count == 0 && selected == null, focusRefresh);
            return;
        }
        soundOutput = selected.Id;
        var current = endpoint;
        // Whether the controlled output is the one the tile shows, so user changes reach the tile.
        bool defaultOutput = selected.Default;
        var picker = new ComboBox
        {
            Header = "Controlar salida",
            ItemsSource = outputs
                .Select(o => o.Name + (o.Default ? " · Predeterminada" : ""))
                .ToArray(),
            SelectedIndex = outputs.ToList().FindIndex(o => o.Id == selected.Id),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        body.Children.Add(picker);
        // Status and errors sit directly under the output controls they refer to.
        body.Children.Add(status);

        var number = Ui.Text("", 42, bold: true);
        var percent = Ui.Text("%", 20, Ui.MutedColor);
        percent.VerticalAlignment = VerticalAlignment.Bottom;
        percent.Margin = new Thickness(0, 0, 0, 8);
        var reading = Ui.Stack(3, true);
        reading.HorizontalAlignment = HorizontalAlignment.Center;
        reading.Children.Add(number);
        reading.Children.Add(percent);
        var stateText = Ui.Text("", 12, Ui.MutedColor);
        stateText.TextAlignment = TextAlignment.Center;
        var card = Ui.Stack(0);
        card.Children.Add(reading);
        card.Children.Add(stateText);
        body.Children.Add(Ui.Card(card, 12));
        var slider = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Header = "Volumen de la salida",
            StepFrequency = 1,
        };
        AutomationProperties.SetName(slider, "Volumen de la salida");
        body.Children.Add(slider);
        var outputInteraction = new ControlInteraction(slider);
        OutputControls? controls = null;
        var mute = Ui.Button("Silenciar salida", "Silenciar la salida", ToggleMute);
        body.Children.Add(mute);
        var output = controls = new OutputControls
        {
            Number = number,
            State = stateText,
            Reading = reading,
            Slider = slider,
            Mute = mute,
        };
        var lastInteraction = DateTimeOffset.MinValue;
        var volumeWrites = new CoalescedWrite(value =>
        {
            try
            {
                current.SetVolume((float)value / 100);
            }
            catch (Exception e) when (e is COMException or InvalidCastException)
            {
                status.Text = "La salida ha cambiado. Actualiza los dispositivos.";
            }
        });
        slider.ValueChanged += (_, e) =>
        {
            if (output.Syncing)
                return;
            lastInteraction = time.GetLocalNow();
            SetText(number, $"{e.NewValue:0}");
            volumeWrites.Set(e.NewValue);
            ReportPanelReading(
                defaultOutput,
                ((int)Math.Round(e.NewValue), output.ShownMuted ?? false)
            );
        };
        void ToggleMute()
        {
            try
            {
                if (controls == null)
                    return;
                current.SetMute(!current.Read().Muted);
                var reading = current.Read();
                ShowOutput(controls, reading, slider: false);
                ReportPanelReading(defaultOutput, reading);
            }
            catch (Exception e) when (e is COMException or InvalidCastException)
            {
                status.Text = "La salida ya no está disponible.";
            }
        }

        var appsHeader = Ui.Text("VOLUMEN POR APLICACIÓN", 11, Ui.MutedColor, true);
        appsHeader.Margin = new Thickness(0, 6, 0, 0);
        body.Children.Add(appsHeader);
        var activeHost = Ui.Stack(8);
        var idleHost = Ui.Stack(8);
        var idle = new Expander
        {
            Content = idleHost,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Visibility = Visibility.Collapsed,
        };
        var emptySessions = Ui.Text(
            "Abre una aplicación con audio para mostrar su control aquí.",
            12,
            Ui.MutedColor
        );
        body.Children.Add(activeHost);
        body.Children.Add(idle);
        body.Children.Add(emptySessions);
        var rows = new Dictionary<string, SessionRow>();
        var sessionWrites = new List<CoalescedWrite> { volumeWrites };
        bool firstSessions = true;

        void Sessions()
        {
            var sessions = current.ReadSessions();
            var existing = sessions.Select(s => s.Id).ToHashSet();
            foreach (var key in rows.Keys.Where(k => !existing.Contains(k)).ToArray())
            {
                activeHost.Children.Remove(rows[key].Host);
                idleHost.Children.Remove(rows[key].Host);
                rows.Remove(key);
            }
            foreach (var session in sessions)
            {
                if (!rows.TryGetValue(session.Id, out var row))
                {
                    row = new SessionRow(session, current, status, time);
                    sessionWrites.Add(row.Writes);
                    rows[session.Id] = row;
                    (session.Active ? activeHost : idleHost).Children.Add(row.Host);
                    if (!firstSessions)
                        Ui.Enter(row.Host);
                }
                else
                {
                    row.Update(session);
                    var target = session.Active ? activeHost : idleHost;
                    // Move between active and waiting only when the row does not hold focus.
                    if (!target.Children.Contains(row.Host) && !row.HasFocus)
                    {
                        (session.Active ? idleHost : activeHost).Children.Remove(row.Host);
                        target.Children.Add(row.Host);
                    }
                }
            }
            firstSessions = false;
            activeHost.Visibility =
                activeHost.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            int waiting = idleHost.Children.Count;
            idle.Visibility = waiting > 0 ? Visibility.Visible : Visibility.Collapsed;
            string header = waiting == 1 ? "1 en espera" : $"{waiting} en espera";
            if (idle.Header as string != header)
                idle.Header = header;
            emptySessions.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void ShowEndpoint()
        {
            output.ShownMuted = null;
            ShowOutput(output, current.Read(), slider: true);
            Sessions();
        }

        picker.SelectionChanged += (_, _) =>
        {
            if (picker.SelectedIndex < 0 || outputs[picker.SelectedIndex].Id == current.Id)
                return;
            AudioEndpoint next;
            try
            {
                next = AudioEndpoint.Open(outputs[picker.SelectedIndex].Id);
            }
            catch (Exception e) when (e is COMException or InvalidCastException)
            {
                status.Text = "Esa salida ya no está disponible. Actualiza los dispositivos.";
                return;
            }
            // Only the volume and the application list change; focus stays on the picker.
            foreach (var write in sessionWrites)
                write.Complete();
            sessionWrites.Clear();
            sessionWrites.Add(volumeWrites);
            current.Dispose();
            current = next;
            soundOutput = next.Id;
            defaultOutput = outputs[picker.SelectedIndex].Default;
            status.Text = "";
            rows.Clear();
            activeHost.Children.Clear();
            idleHost.Children.Clear();
            firstSessions = true;
            slider.IsEnabled = mute.IsEnabled = true;
            try
            {
                ShowEndpoint();
            }
            catch (Exception e) when (e is COMException or InvalidCastException)
            {
                status.Text = "Esa salida ya no está disponible. Actualiza los dispositivos.";
            }
        };

        try
        {
            ShowEndpoint();
        }
        catch (Exception e) when (e is COMException or InvalidCastException)
        {
            status.Text = "Esta salida se ha desconectado. Actualiza para elegir otra.";
        }

        var lastPoll = time.GetLocalNow();
        DateTimeOffset? lostAt = null;
        var retry = TimeSpan.FromSeconds(5);
        // Live page update: it runs only while this panel page is visible, so the 2-second
        // read never happens with the panel closed.
        void Update()
        {
            var now = time.GetLocalNow();
            if (lostAt is { } lost)
            {
                // After the output disappears, look for it with backoff and re-render once.
                if (now - lost < retry)
                    return;
                lostAt = now;
                retry = TimeSpan.FromSeconds(Math.Min(retry.TotalSeconds * 2, 30));
                try
                {
                    if (Outputs().Any(o => o.Id == current.Id))
                        RenderSoundMixer(false);
                }
                catch (Exception e) when (e is COMException or InvalidCastException) { }
                return;
            }
            if (now - lastPoll < TimeSpan.FromSeconds(2))
                return;
            lastPoll = now;
            try
            {
                bool idleSlider =
                    now - lastInteraction > TimeSpan.FromSeconds(1)
                    && !outputInteraction.Active
                    && !volumeWrites.Busy;
                ShowOutput(output, current.Read(), idleSlider);
                Sessions();
            }
            catch (Exception e) when (e is COMException or InvalidCastException)
            {
                slider.IsEnabled = false;
                mute.IsEnabled = false;
                status.Text = "Esta salida se ha desconectado. Se volverá a mostrar cuando vuelva.";
                lostAt = now;
            }
        }

        var refresh = Ui.Button(
            "Actualizar dispositivos",
            "Actualizar salidas y aplicaciones de audio",
            () => RenderSoundMixer(true)
        );
        body.Children.Add(refresh);
        body.Children.Add(
            Ui.Button(
                "Salida predeterminada y ajustes ↗",
                "Abrir ajustes de sonido de Windows",
                () => windowServices.Launch("ms-settings:sound")
            )
        );
        body.Children.Add(
            Ui.Text(
                "Controla el volumen de esta salida y sus aplicaciones. Para cambiar la salida predeterminada, abre los ajustes de sonido de Windows.",
                11,
                Ui.MutedColor
            )
        );
        if (focusRefresh)
            FocusWhenLoaded(refresh);
        panels.ShowLivePage(
            new(
                PageIds.Sound,
                "A tu volumen",
                "SALIDAS · MEZCLADOR · EN DIRECTO",
                body,
                Update,
                Release: () =>
                {
                    foreach (var write in sessionWrites)
                        write.Complete();
                    current.Dispose();
                },
                InitialFocus: slider
            )
        );
    }

    void RenderUnavailable(StackPanel body, bool noOutputs, bool focusRefresh)
    {
        body.Children.Add(
            Ui.Text(
                noOutputs
                    ? "No hay salidas de audio disponibles. Conecta tus altavoces o auriculares y actualiza."
                    : "Windows no ha facilitado los dispositivos de audio.",
                14,
                noOutputs ? null : Ui.MutedColor
            )
        );
        var refresh = Ui.Button("Actualizar", "Actualizar audio", () => RenderSoundMixer(true));
        body.Children.Add(refresh);
        body.Children.Add(
            Ui.Button("Ajustes de sonido ↗", "Abrir ajustes de sonido", () =>
                windowServices.Launch("ms-settings:sound")
            )
        );
        if (focusRefresh)
            FocusWhenLoaded(refresh);
        panels.ShowPage(PageIds.Sound, "A tu volumen", "SONIDO", body);
    }

    /// <summary>A compact application row: name and state, a mute icon and a volume slider.</summary>
    sealed class SessionRow
    {
        readonly TextBlock value;
        readonly Button silence;
        readonly FontIcon silenceGlyph;
        readonly Slider volume;
        readonly ControlInteraction interaction;
        readonly TimeProvider time;
        readonly string name;
        DateTimeOffset changed = DateTimeOffset.MinValue;
        AudioSession latest;
        bool updating;

        public SessionRow(
            AudioSession session,
            AudioEndpoint endpoint,
            TextBlock status,
            TimeProvider time
        )
        {
            this.time = time;
            latest = session;
            name = session.Name;
            var grid = new Grid { ColumnSpacing = 8, RowSpacing = 2 };
            grid.ColumnDefinitions.Add(new());
            grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
            var text = Ui.Stack(1);
            var title = Ui.Text(session.Name, 13, bold: true);
            title.TextWrapping = TextWrapping.NoWrap;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            ToolTipService.SetToolTip(title, session.Name);
            value = Ui.Text("", 11, Ui.MutedColor);
            text.Children.Add(title);
            text.Children.Add(value);
            grid.Children.Add(text);
            silenceGlyph = Ui.Glyph("", 15);
            silence = new Button
            {
                Content = silenceGlyph,
                Width = 36,
                Height = 36,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(10),
                Background = Ui.Brush(DockColors.Transparent),
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            silence.Click += (_, _) =>
                ((App)Application.Current).RunUiAction(() =>
                {
                    bool next = !latest.Muted;
                    try
                    {
                        if (!endpoint.SetSession(latest.Id, muted: next))
                        {
                            status.Text = "La sesión terminó. Actualiza las aplicaciones.";
                            return;
                        }
                        // Show the new state now instead of waiting for the next read.
                        Update(latest with { Muted = next });
                    }
                    catch (Exception e) when (e is COMException or InvalidCastException)
                    {
                        status.Text = "No se pudo cambiar esta sesión.";
                    }
                });
            Grid.SetColumn(silence, 1);
            grid.Children.Add(silence);
            volume = new Slider
            {
                Minimum = 0,
                Maximum = 100,
                StepFrequency = 1,
                Value = session.Volume,
                Margin = new Thickness(0, -4, 0, -6),
            };
            AutomationProperties.SetName(volume, "Volumen de " + session.Name);
            interaction = new ControlInteraction(volume);
            Writes = new CoalescedWrite(level =>
            {
                try
                {
                    if (!endpoint.SetSession(latest.Id, level: (float)level / 100))
                        status.Text = "La sesión terminó.";
                }
                catch (Exception e) when (e is COMException or InvalidCastException)
                {
                    status.Text = "No se pudo cambiar el volumen.";
                }
            });
            volume.ValueChanged += (_, e) =>
            {
                if (updating)
                    return;
                changed = time.GetLocalNow();
                latest = latest with { Volume = (int)Math.Round(e.NewValue) };
                ShowState();
                Writes.Set(e.NewValue);
            };
            Grid.SetRow(volume, 1);
            Grid.SetColumnSpan(volume, 2);
            grid.Children.Add(volume);
            Host = Ui.Card(grid, 10);
            Update(session);
        }

        public Border Host { get; }
        public CoalescedWrite Writes { get; }

        public bool HasFocus =>
            Host.XamlRoot != null
            && Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(Host.XamlRoot)
                is DependencyObject focused
            && IsWithin(focused);

        bool IsWithin(DependencyObject element)
        {
            for (var node = element; node != null; node = VisualTreeHelper.GetParent(node))
                if (node == Host)
                    return true;
            return false;
        }

        void ShowState()
        {
            string state =
                latest.Muted ? "Silenciado"
                : latest.Active ? "Reproduciendo"
                : "En espera";
            SetText(value, $"{latest.Volume} % · {state}");
        }

        public void Update(AudioSession reading)
        {
            bool mutedChanged = reading.Muted != latest.Muted;
            latest = reading;
            ShowState();
            string glyph = reading.Muted ? "" : "";
            if (silenceGlyph.Glyph != glyph)
                silenceGlyph.Glyph = glyph;
            string label = reading.Muted ? "Activar sonido de " + name : "Silenciar " + name;
            if (mutedChanged || AutomationProperties.GetName(silence) != label)
            {
                AutomationProperties.SetName(silence, label);
                ToolTipService.SetToolTip(silence, label);
            }
            if (
                time.GetLocalNow() - changed > TimeSpan.FromSeconds(1)
                && !interaction.Active
                && !Writes.Busy
                && volume.Value != reading.Volume
            )
            {
                updating = true;
                volume.Value = reading.Volume;
                updating = false;
            }
        }
    }
}
