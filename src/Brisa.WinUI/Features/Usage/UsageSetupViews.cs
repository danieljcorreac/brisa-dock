using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace Brisa.WinUI;

internal sealed partial class UsageService
{
    /// <summary>A labelled block of the consent page: a small heading over its sentences.</summary>
    static FrameworkElement ConsentBlock(string heading, string text, bool first)
    {
        var block = Ui.Stack(4);
        block.Children.Add(Ui.Text(heading.ToUpper(Ui.Spanish), 11, Ui.MutedColor, true));
        var sentences = Ui.Text(text, 13);
        sentences.IsTextSelectionEnabled = true;
        block.Children.Add(sentences);
        return new Border
        {
            Child = block,
            Padding = new Thickness(0, first ? 0 : 12, 0, 12),
            BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0),
            BorderBrush = Ui.TextBrush(Ui.Palette.Hairline),
        };
    }

    public void ShowClaudeDirectConsent()
    {
        var body = Ui.Stack(12);
        body.Children.Add(
            Ui.Text(
                "Para obtener cuotas actuales, Fable y reinicios, Brisa necesita usar la sesión de Claude Desktop.",
                16,
                bold: true
            )
        );
        // The same sentences as always, grouped by question. Wording and meaning do not change.
        var blocks = Ui.Stack(0);
        blocks.Children.Add(
            ConsentBlock(
                "Qué se usa",
                "Sólo se descifra en memoria la sesión de la cuenta local.",
                true
            )
        );
        blocks.Children.Add(
            ConsentBlock(
                "A dónde se envía",
                "El token se envía exclusivamente a https://api.anthropic.com/api/oauth/usage, mediante una consulta de lectura sin conversaciones.",
                false
            )
        );
        blocks.Children.Add(
            ConsentBlock(
                "Qué se guarda",
                "No se guarda en Brisa, no se renueva ni se copia a otros destinos. Se conserva únicamente el historial de porcentajes y reinicios.",
                false
            )
        );
        blocks.Children.Add(
            ConsentBlock(
                "Cómo desactivarlo",
                "Puedes desactivarlo desde Usar sólo historial local o Desconectar de Brisa. No se cambia tu inicio de sesión en Claude.",
                false
            )
        );
        body.Children.Add(Ui.Card(blocks, 14));
        body.Children.Add(
            Ui.Button(
                "Autorizar consulta directa",
                "Autorizar el uso de la sesión de Desktop sólo para consultar cuotas",
                () =>
                {
                    settings.ClaudeSource = ClaudeSource.Desktop;
                    settings.ClaudeDesktopDirect = true;
                    claudeStep = ClaudeConnectStep.None;
                    data[WidgetIds.Claude] = UsageSnapshot.Empty(WidgetIds.Claude, "");
                    // The first query either answers or, within a bounded time, gives a reason.
                    data.BeginClaudeConnect();
                    preferences.Save();
                    data.ResetPoll();
                    // Show the panel first so the query's progress appears on it.
                    ShowUsage(WidgetIds.Claude);
                    _ = RefreshUsageAsync(true, WidgetIds.Claude);
                },
                true
            )
        );
        body.Children.Add(
            Ui.Button("Volver", "Volver sin activar consulta directa", () =>
                ShowUsage(WidgetIds.Claude)
            )
        );
        panels.ShowPage(
            PageIds.ClaudeDirectConsent,
            "Consulta directa de Claude",
            "SESIÓN LOCAL · SÓLO CUOTAS",
            body
        );
    }

    /// <summary>Whether the bundled bridge exists (a review fixture can simulate its absence).</summary>
    static bool BridgeInstalled(string path) =>
        !(
            LaunchOptions.Current.ReviewFixtures
            && LaunchOptions.Current.Has("--review-bridge-missing")
        ) && System.IO.File.Exists(path);

    static string BridgePath =>
        System.IO.Path.Combine(AppContext.BaseDirectory, "bridge", "BrisaBridge.exe");

    // The step the last "Conectar Claude" left for the user, until a reading arrives.
    ClaudeConnectStep claudeStep;
    bool claudeConnecting;

    /// <summary>
    /// "Conectar Claude": reads, without sending anything, what this computer holds — the
    /// Claude Code bridge file first, then Claude Desktop's local history — and uses the first
    /// source with a reading (Core <see cref="ClaudeConnection.Decide"/>). It never turns on the
    /// Desktop direct query and never changes consent. Without any local reading it keeps or
    /// picks the source that can still appear and names the one next step.
    /// </summary>
    async Task ConnectClaudeAsync()
    {
        if (claudeConnecting)
            return;
        claudeConnecting = true;
        claudeStep = ClaudeConnectStep.None;
        try
        {
            var before = data[WidgetIds.Claude];
            if (before.Windows.Count == 0)
                data[WidgetIds.Claude] = UsageSnapshot.Empty(WidgetIds.Claude, "") with
                {
                    State = ConnectionState.Loading,
                };
            work.Refresh();
            var (probe, bridgeReading, desktopReading) = await ProbeClaudeAsync();
            if (work.Closing)
                return;
            var options = LaunchOptions.Current;
            if (
                options.ReviewFixtures
                && !options.Has("--review-claude-found-code")
                && !options.Has("--review-claude-found-desktop")
                && !options.Has("--review-claude-found-none")
            )
            {
                // Review fixtures look at nothing on this computer and query no provider.
                data.BeginClaudeConnect();
                return;
            }
            var plan = ClaudeConnection.Decide(probe);
            claudeStep = plan.Step;
            var source = plan.Source ?? settings.ClaudeSource;
            if (plan.Source is { } chosen && chosen != settings.ClaudeSource)
            {
                settings.ClaudeSource = chosen;
                preferences.Save();
                data.ResetPoll();
            }
            if (plan.Source == null)
            {
                // Nothing changes: show the source in use as it was.
                data[WidgetIds.Claude] = before;
            }
            else if (LaunchOptions.Current.ReviewFixtures)
                data[WidgetIds.Claude] = ReviewConnectResult(source);
            else if (!ClaudeConnection.ReadsLocally(source, settings.ClaudeDesktopDirect))
            {
                // Desktop was already in use with its consented direct query: read it that way.
                data.BeginClaudeConnect();
                _ = RefreshUsageAsync(true, WidgetIds.Claude);
            }
            else
            {
                // The probe already read the chosen file; show it now. The forced check that
                // follows records it in the history under the usual manual budget.
                data[WidgetIds.Claude] =
                    source == ClaudeSource.Code ? bridgeReading : desktopReading;
                data.BeginClaudeConnect();
                _ = RefreshUsageAsync(true, WidgetIds.Claude);
            }
        }
        finally
        {
            claudeConnecting = false;
            work.Refresh();
            panels.RefreshLivePage(WidgetIds.Claude);
        }
    }

    /// <summary>Reads both local Claude sources off the UI thread. Review fixtures read nothing.</summary>
    async Task<(
        ClaudeConnectProbe Probe,
        UsageSnapshot Bridge,
        UsageSnapshot Desktop
    )> ProbeClaudeAsync()
    {
        bool installed = BridgeInstalled(BridgePath);
        if (LaunchOptions.Current.ReviewFixtures)
        {
            var options = LaunchOptions.Current;
            if (options.Has("--review-usage-slow"))
                await Task.Delay(TimeSpan.FromSeconds(1.5), time);
            ClaudeLocalReading Found(string flag) =>
                options.Has(flag) ? ClaudeLocalReading.Available : ClaudeLocalReading.Missing;
            var empty = UsageSnapshot.Empty(WidgetIds.Claude, "");
            return (
                new(
                    Found("--review-claude-found-code"),
                    Found("--review-claude-found-desktop"),
                    installed,
                    settings.ClaudeDesktopDirect,
                    settings.ClaudeSource
                ),
                empty,
                empty
            );
        }
        var lifetime = work.Lifetime;
        var bridge = await Task.Run(() =>
            new ClaudeFileProvider(directoryPath, time).RefreshAsync(lifetime)
        );
        var history = await Task.Run(() =>
            new ClaudeDesktopProvider(clock: time).RefreshAsync(lifetime)
        );
        return (
            new(
                ClaudeConnection.Classify(bridge),
                ClaudeConnection.Classify(history),
                installed,
                settings.ClaudeDesktopDirect,
                settings.ClaudeSource
            ),
            bridge,
            history
        );
    }

    /// <summary>
    /// Review fixtures only: the result of a connection without asking any provider. A source
    /// the fixture flags "found" shows sample percentages labelled as such; otherwise the panel
    /// says that this mode does not query Claude.
    /// </summary>
    UsageSnapshot ReviewConnectResult(ClaudeSource source)
    {
        var options = LaunchOptions.Current;
        bool found =
            source == ClaudeSource.Code && options.Has("--review-claude-found-code")
            || source == ClaudeSource.Desktop && options.Has("--review-claude-found-desktop");
        if (!found)
            return UsageSnapshot.Empty(WidgetIds.Claude, UsageNotice.ReviewNotQueried);
        var now = time.GetLocalNow();
        return new(
            WidgetIds.Claude,
            ConnectionState.Connected,
            "Datos de ejemplo",
            "Revisión visual · datos de ejemplo",
            now,
            [
                new(QuotaWindows.ShortSession, 41, now.AddHours(3), 300),
                new(QuotaWindows.Week, 58, now.AddDays(4), 10080),
            ]
        );
    }

    /// <summary>The single next step after a connection attempt, as one accent button.</summary>
    Button? ClaudeStepButton(ClaudeConnectStep step) =>
        step switch
        {
            ClaudeConnectStep.SetUpBridge => Ui.Button(
                "Configurar puente",
                "Siguiente paso: configurar puente de Claude Code",
                ShowClaudeSetup,
                true
            ),
            ClaudeConnectStep.InstallDesktop => Ui.Button(
                "Descargar Claude Desktop",
                "Siguiente paso: descargar Claude Desktop",
                () => windowServices.Launch("https://claude.ai/download"),
                true
            ),
            ClaudeConnectStep.ConfirmDesktop => Ui.Button(
                "Usar Claude Desktop",
                "Usar Claude Desktop con su consulta directa autorizada",
                () =>
                {
                    claudeStep = ClaudeConnectStep.None;
                    settings.ClaudeSource = ClaudeSource.Desktop;
                    preferences.Save();
                    data.ResetPoll();
                    data.BeginClaudeConnect();
                    work.Refresh();
                    _ = RefreshUsageAsync(true, WidgetIds.Claude);
                },
                true
            ),
            _ => null,
        };

    static FrameworkElement Step(int number, string text)
    {
        var row = new Grid { ColumnSpacing = 10 };
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new());
        var digit = Ui.Text(number.ToString(Ui.Spanish), 12, bold: true);
        digit.HorizontalAlignment = HorizontalAlignment.Center;
        digit.Foreground = Ui.HighlightTextBrush();
        row.Children.Add(
            new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(12),
                Background = Ui.HighlightBrush(),
                Child = digit,
                VerticalAlignment = VerticalAlignment.Top,
            }
        );
        var line = Ui.Text(text, 13);
        Grid.SetColumn(line, 1);
        row.Children.Add(line);
        return row;
    }

    public void ShowClaudeSetup()
    {
        string bridgePath = System.IO.Path.Combine(
            AppContext.BaseDirectory,
            "bridge",
            "BrisaBridge.exe"
        );
        string snippet = ClaudeBridgeSetup.StatusLineSnippet(bridgePath, directoryPath);
        var body = Ui.Stack(12);
        bool installed = BridgeInstalled(bridgePath);
        if (!installed)
        {
            var warning = new Grid { ColumnSpacing = 10 };
            warning.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            warning.ColumnDefinitions.Add(new());
            var glyph = Ui.Glyph(ProviderPresentation.NearLimitGlyph, 16);
            glyph.Foreground = Ui.MeterInk(Ui.Palette.QuotaWarning);
            glyph.VerticalAlignment = VerticalAlignment.Top;
            warning.Children.Add(glyph);
            var text = Ui.Text(
                "No se encuentra el puente en esta instalación (bridge/BrisaBridge.exe), así que la configuración de abajo no funcionaría todavía. Reinstala Brisa o usa Claude Desktop como fuente.",
                12
            );
            Grid.SetColumn(text, 1);
            warning.Children.Add(text);
            body.Children.Add(Ui.Card(warning, 12));
        }
        var steps = Ui.Stack(10);
        steps.Children.Add(Step(1, "Ten Claude Code instalado e inicia sesión en él."));
        steps.Children.Add(
            Step(
                2,
                "Añade la propiedad statusLine de abajo a tu archivo .claude/settings.json. Conserva las demás propiedades."
            )
        );
        steps.Children.Add(
            Step(3, "Usa Claude Code y vuelve al dock: la cuota llegará al puente local.")
        );
        body.Children.Add(steps);
        body.Children.Add(
            Ui.Text(
                "Si ya tienes una statusLine personalizada, tendrás que combinar ambas. Brisa no sustituye tu configuración automáticamente.",
                12,
                Ui.MutedColor
            )
        );
        var code = Ui.Text(snippet, 11);
        code.IsTextSelectionEnabled = true;
        code.FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas");
        var codeView = new ScrollViewer
        {
            Content = code,
            MinHeight = 120,
            MaxHeight = 210,
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
            codeView,
            "Configuración del puente de Claude Code"
        );
        body.Children.Add(Ui.Card(codeView, 12));
        Button? copy = null;
        var copied = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        copied.Tick += (_, _) =>
        {
            copied.Stop();
            if (copy?.Content is TextBlock label)
                label.Text = "Copiar configuración";
        };
        body.Unloaded += (_, _) => copied.Stop();
        copy = Ui.Button(
            "Copiar configuración",
            "Copiar configuración del puente",
            () =>
            {
                var package = new DataPackage();
                package.SetText(snippet);
                Clipboard.SetContent(package);
                if (copy?.Content is TextBlock label)
                    label.Text = "Copiado";
                copied.Stop();
                copied.Start();
            },
            installed
        );
        // Copying a command that points at a missing executable would only fail later.
        copy.IsEnabled = installed;
        body.Children.Add(copy);
        body.Children.Add(
            Ui.Button("Abrir documentación de Claude", "Abrir documentación de statusLine", () =>
                windowServices.Launch("https://code.claude.com/docs/en/statusline")
            )
        );
        // Live status of the bridge reading, so the user sees when the first reading arrives.
        var status = new QuotaStateLabel();
        var statusMessage = Ui.Text("", 12, Ui.MutedColor);
        var statusBox = Ui.Stack(6);
        statusBox.Children.Add(Ui.Text("ESTADO DEL PUENTE", 11, Ui.MutedColor, true));
        statusBox.Children.Add(status.Root);
        statusBox.Children.Add(statusMessage);
        statusBox.Children.Add(
            Ui.Button("Comprobar ahora", "Comprobar ahora la lectura del puente", () =>
                _ = RefreshUsageAsync(true, WidgetIds.Claude)
            )
        );
        body.Children.Add(Ui.Card(statusBox, 12));
        body.Children.Add(
            Ui.Text(
                "El puente guarda sólo porcentajes y reinicios en este PC. No recibe claves ni guarda el resto de los datos de la sesión.",
                12,
                Ui.MutedColor
            )
        );
        UsageSnapshot? shown = null;
        DateTimeOffset redrawAt = default;
        void Update()
        {
            var now = time.GetLocalNow();
            var snapshot = data[WidgetIds.Claude];
            if (ReferenceEquals(shown, snapshot) && now < redrawAt)
                return;
            shown = snapshot;
            redrawAt = QuotaDisplay.NextChange(snapshot, now);
            bool enabled = Enabled(WidgetIds.Claude);
            var state = QuotaDisplay.StateOf(snapshot, now);
            status.Set(state, UsageText.Status(WidgetIds.Claude, state, enabled, snapshot.Notice));
            string text =
                settings.ClaudeSource != ClaudeSource.Code
                    ? "La fuente elegida no es Claude Code. Elígela en Conexión y opciones, Elegir otra fuente, para usar el puente."
                : snapshot.UpdatedAt is { } updated
                && state is QuotaDisplayState.Current or QuotaDisplayState.Previous
                    ? "Última lectura " + UsageText.Reading(updated, now)
                : UsageText.Message(snapshot, enabled, now);
            SetUsageText(statusMessage, text);
            statusMessage.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        Update();
        panels.ShowLivePage(
            new(
                PageIds.ClaudeSetup,
                "Conectar Claude",
                "PUENTE LOCAL · CONFIGURACIÓN VOLUNTARIA",
                body,
                Update
            )
        );
    }
}
