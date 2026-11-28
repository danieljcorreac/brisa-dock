using System.IO;
using System.Text.Json;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;

namespace Brisa.WinUI;

internal sealed partial class UsageService
{
    internal static string UsageInk(string id, double percent) =>
        Ui.HighContrast ? Ui.Accent
        : percent >= 85 ? Ui.Palette.QuotaWarning
        : id == WidgetIds.Claude ? Ui.Palette.ClaudeQuota
        : Ui.Palette.CodexQuota;

    static string QuotaShortLabel(QuotaWindow window) =>
        window.DurationMinutes == 300 ? QuotaWindows.ShortSession
        : QuotaWindows.DisplayKind(window) == QuotaWindowKind.Week ? QuotaWindows.Week
        : window.Label;

    internal static Border UsageLogo(string id)
    {
        var art = new Canvas
        {
            Width = 24,
            Height = 24,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var ink = Ui.Brush(id == WidgetIds.Claude ? DockColors.ClaudeMark : DockColors.CodexMark);
        if (id == WidgetIds.Claude)
        {
            for (int i = 0; i < 12; i++)
            {
                double angle = i * Math.PI / 6;
                art.Children.Add(
                    new Microsoft.UI.Xaml.Shapes.Line
                    {
                        X1 = 12 + Math.Cos(angle) * 3,
                        Y1 = 12 + Math.Sin(angle) * 3,
                        X2 = 12 + Math.Cos(angle) * 10,
                        Y2 = 12 + Math.Sin(angle) * 10,
                        Stroke = ink,
                        StrokeThickness = 2,
                        StrokeStartLineCap = Microsoft.UI.Xaml.Media.PenLineCap.Round,
                        StrokeEndLineCap = Microsoft.UI.Xaml.Media.PenLineCap.Round,
                    }
                );
            }
        }
        else
        {
            art.Children.Add(
                new Image
                {
                    Width = 24,
                    Height = 24,
                    Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
                    Source = new Microsoft.UI.Xaml.Media.Imaging.SvgImageSource(
                        new Uri("ms-appx:///Assets/OpenAI.svg")
                    ),
                }
            );
        }
        return new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(10),
            Background = Ui.Brush(
                id == WidgetIds.Claude
                    ? DockColors.ClaudeMarkBackground
                    : DockColors.CodexMarkBackground
            ),
            Child = art,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    public (FrameworkElement, Action?) BuildUsageTile(string id, Action open)
    {
        string accent =
            id == WidgetIds.Claude ? DockColors.ClaudeTileAccent : DockColors.CodexTileAccent;
        var layout = Ui.Stack(9, true);
        layout.VerticalAlignment = VerticalAlignment.Center;
        layout.Children.Add(UsageLogo(id));
        var info = Ui.Stack(2);
        info.Width = 164;
        var title = Ui.Text(id == WidgetIds.Claude ? "Claude" : "ChatGPT · Codex", 11, bold: true);
        title.Height = 15;
        info.Children.Add(title);
        title.TextWrapping = TextWrapping.NoWrap;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        var line = Ui.Text("Conectar mi plan", 10, Ui.MutedColor);
        info.Children.Add(line);
        var bars = Ui.Stack(1);
        info.Children.Add(bars);
        layout.Children.Add(info);
        var meters = new List<(TextBlock Label, QuotaMeter Meter, TextBlock Number)>();
        ConnectionState? displayedState = null;
        QuotaWindow[] displayedWindows = [];
        IReadOnlyList<QuotaWindow>? lastWindowsReference = null;
        void Update()
        {
            var snapshot = data[id].WithFreshness(DateTimeOffset.Now);
            if (
                displayedState == snapshot.State
                && ReferenceEquals(lastWindowsReference, snapshot.Windows)
            )
                return;
            lastWindowsReference = snapshot.Windows;
            var windows = snapshot.Windows.Take(id == WidgetIds.Claude ? 3 : 2).ToArray();
            if (displayedState == snapshot.State && displayedWindows.SequenceEqual(windows))
                return;
            displayedState = snapshot.State;
            displayedWindows = windows;
            line.Visibility =
                snapshot.Windows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            title.Text =
                (id == WidgetIds.Claude ? "Claude" : "ChatGPT · Codex")
                + (snapshot.IsPreviousReading ? " · anterior" : "");
            while (meters.Count > windows.Length)
            {
                bars.Children.RemoveAt(bars.Children.Count - 1);
                meters.RemoveAt(meters.Count - 1);
            }
            if (snapshot.Windows.Count == 0)
            {
                line.Text =
                    snapshot.State == ConnectionState.Loading ? "Consultando…"
                    : snapshot.State == ConnectionState.Error ? "Revisar conexión"
                    : snapshot.State == ConnectionState.Unavailable ? "Cuota no disponible"
                    : "Conectar mi plan  ↗";
                return;
            }
            for (int i = 0; i < windows.Length; i++)
            {
                var w = windows[i];
                string color = snapshot.IsPreviousReading
                    ? Ui.MutedColor
                    : UsageInk(id, w.UsedPercent);
                if (i < meters.Count)
                {
                    var existing = meters[i];
                    existing.Label.Text = QuotaShortLabel(w);
                    existing.Meter.Set(w.UsedPercent, color);
                    existing.Number.Text = $"{w.UsedPercent:0}%";
                    continue;
                }
                var barRow = new Grid { Height = 13, ColumnSpacing = 5 };
                barRow.ColumnDefinitions.Add(new() { Width = new GridLength(43) });
                barRow.ColumnDefinitions.Add(
                    new() { Width = new GridLength(1, GridUnitType.Star) }
                );
                barRow.ColumnDefinitions.Add(new() { Width = new GridLength(32) });
                var label = Ui.Text(QuotaShortLabel(w), 10, Ui.MutedColor);
                barRow.Children.Add(label);
                var progress = new QuotaMeter(w.UsedPercent, 4, color);
                Grid.SetColumn(progress, 1);
                barRow.Children.Add(progress);
                var number = Ui.Text($"{w.UsedPercent:0}%", 10, bold: true);
                number.HorizontalAlignment = HorizontalAlignment.Right;
                Grid.SetColumn(number, 2);
                barRow.Children.Add(number);
                bars.Children.Add(barRow);
                meters.Add((label, progress, number));
            }
        }
        var tile = tiles.Tile(
            layout,
            id == WidgetIds.Claude ? "Claude · uso del plan" : "ChatGPT · límites de Codex",
            open,
            226
        );
        tile.Padding = new Thickness(6, 2, 6, 2);
        return (tile, Update);
    }

    public void ShowUsage(string id)
    {
        var snapshot = data[id].WithFreshness(DateTimeOffset.Now);
        var body = Ui.Stack(12);
        string accent =
            id == WidgetIds.Claude ? DockColors.ClaudeTileAccent : DockColors.CodexTileAccent;
        static string Status(ConnectionState state) =>
            state switch
            {
                ConnectionState.Connected => "Conectado",
                ConnectionState.Loading => "Consultando tu cuota…",
                ConnectionState.Stale => "Lectura anterior",
                ConnectionState.Error => "Revisar conexión",
                ConnectionState.Unavailable => "Cuota no disponible",
                _ => "Conecta tu plan",
            };
        var identity = Ui.Stack(10, true);
        identity.Children.Add(UsageLogo(id));
        var identityText = Ui.Stack(3);
        identityText.Children.Add(
            Ui.Text(id == WidgetIds.Claude ? "Claude" : "ChatGPT · Codex", 18, bold: true)
        );
        var stateLabel = Ui.Text(Status(snapshot.State), 12, Ui.Accent);
        identityText.Children.Add(stateLabel);
        identity.Children.Add(identityText);
        body.Children.Add(identity);
        var message = Ui.Text("", 12, Ui.MutedColor);
        body.Children.Add(message);
        var quotas = Ui.Stack(18);
        var quotaCard = Ui.Card(quotas);
        body.Children.Add(quotaCard);
        var reading = Ui.Text("", 11, Ui.MutedColor);
        body.Children.Add(reading);
        var rows =
            new List<(TextBlock Title, TextBlock Number, QuotaMeter Meter, TextBlock Reset)>();
        void AddQuotaRow(QuotaWindow window, bool previousReading)
        {
            var card = Ui.Stack(8);
            var numbers = new Grid { ColumnSpacing = 12 };
            numbers.ColumnDefinitions.Add(new());
            numbers.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            var title = Ui.Text("", 14, bold: true);
            numbers.Children.Add(title);
            var number = Ui.Text("", 23, bold: true);
            Grid.SetColumn(number, 1);
            numbers.Children.Add(number);
            card.Children.Add(numbers);
            var meter = new QuotaMeter(
                window.UsedPercent,
                6,
                previousReading ? Ui.MutedColor : UsageInk(id, window.UsedPercent)
            );
            card.Children.Add(meter);
            var reset = Ui.Text("", 11, Ui.MutedColor);
            card.Children.Add(reset);
            quotas.Children.Add(card);
            rows.Add((title, number, meter, reset));
        }
        var options = Ui.Stack(12);
        void BuildOptions()
        {
            options.Children.Clear();
            if (id == WidgetIds.Chatgpt)
            {
                options.Children.Add(
                    Ui.Text(
                        "Esta lectura corresponde a los límites que devuelve Codex para tu plan. No cuenta mensajes del chat ni gasto de API.",
                        12,
                        Ui.MutedColor
                    )
                );
                if (!settings.CodexEnabled)
                {
                    options.Children.Add(
                        Ui.Text(
                            "Al conectar, Brisa consulta los límites mediante tu Codex CLI. Codex gestiona la sesión; Brisa no copia sus credenciales ni inicia conversaciones.",
                            12
                        )
                    );
                    options.Children.Add(
                        Ui.Button(
                            "Conectar con Codex CLI",
                            "Conectar con Codex CLI",
                            () =>
                            {
                                settings.CodexEnabled = true;
                                preferences.Save();
                                _ = RefreshUsageAsync(true, WidgetIds.Chatgpt);
                            },
                            true
                        )
                    );
                }
                else
                {
                    options.Children.Add(
                        Ui.Text(
                            "Actualización automática cada cinco minutos. La actualización manual se limita a una cada treinta segundos.",
                            11,
                            Ui.MutedColor
                        )
                    );
                    options.Children.Add(
                        Ui.Button("Desconectar de Brisa", "Desconectar cuota de Codex", () =>
                        {
                            settings.CodexEnabled = false;
                            data[id] = UsageSnapshot.Empty(id, "Conecta tu plan");
                            preferences.Save();
                            work.Refresh();
                            Update();
                        })
                    );
                }
                options.Children.Add(
                    Ui.ButtonAsync(
                        "Elegir codex.exe…",
                        "Elegir ejecutable de Codex",
                        SelectCodexAsync
                    )
                );
                options.Children.Add(
                    Ui.Text(
                        "Si falta una sesión, inicia sesión desde Codex CLI con codex login y vuelve a actualizar.",
                        12,
                        Ui.MutedColor
                    )
                );
                options.Children.Add(
                    Ui.Button("Abrir panel oficial", "Abrir uso de Codex", () =>
                        windowServices.Launch("https://chatgpt.com/codex/settings/usage")
                    )
                );
            }
            else
            {
                options.Children.Add(Ui.Text("ELIGE CÓMO LEER TU CUOTA", 11, Ui.MutedColor, true));
                void SelectSource(ClaudeSource source)
                {
                    settings.ClaudeSource = source;
                    data[id] = UsageSnapshot.Empty(
                        id,
                        source == ClaudeSource.Off
                            ? "Lectura de Claude desactivada."
                            : "Comprobando la fuente elegida…"
                    );
                    data.ResetPoll();
                    preferences.Save();
                    work.Refresh();
                    Update();
                    _ = RefreshUsageAsync(true, WidgetIds.Claude);
                }
                options.Children.Add(
                    Ui.Button(
                        settings.ClaudeSource == ClaudeSource.Desktop
                            ? "✓ Usando Claude Desktop"
                            : "Conectar con Claude Desktop",
                        "Leer cuotas del historial local de Claude Desktop",
                        () => SelectSource(ClaudeSource.Desktop),
                        settings.ClaudeSource == ClaudeSource.Desktop
                    )
                );
                options.Children.Add(
                    Ui.Button(
                        settings.ClaudeSource == ClaudeSource.Code
                            ? "✓ Usando Claude Code"
                            : "Usar Claude Code",
                        "Leer cuotas del puente de Claude Code",
                        () => SelectSource(ClaudeSource.Code),
                        settings.ClaudeSource == ClaudeSource.Code
                    )
                );
                if (settings.ClaudeSource == ClaudeSource.Desktop)
                {
                    if (settings.ClaudeDesktopDirect)
                    {
                        options.Children.Add(
                            Ui.Text(
                                "Consulta directa activada: Brisa usa en memoria la sesión cifrada de Desktop para pedir únicamente tus cuotas a api.anthropic.com. No guarda el token ni inicia conversaciones. Muestra 5 h, semana y Fable cuando Claude las facilita, con sus reinicios.",
                                12,
                                Ui.MutedColor
                            )
                        );
                        options.Children.Add(
                            Ui.Text(
                                "Se consulta como máximo cada cinco minutos. Ante límites de consulta se espera al menos quince minutos. Si la sesión caduca, abre Desktop para renovarla.",
                                11,
                                Ui.MutedColor
                            )
                        );
                        options.Children.Add(
                            Ui.Button(
                                "Usar sólo historial local",
                                "Desactivar consulta directa y acceso a la sesión de Desktop",
                                () =>
                                {
                                    settings.ClaudeDesktopDirect = false;
                                    SelectSource(ClaudeSource.Desktop);
                                }
                            )
                        );
                    }
                    else
                    {
                        options.Children.Add(
                            Ui.Text(
                                "Modo local: el historial de Desktop puede quedar antiguo y no incluye Fable ni reinicios. Comprobar lectura local sólo vuelve a leerlo; no fuerza su actualización.",
                                12,
                                Ui.MutedColor
                            )
                        );
                        options.Children.Add(
                            Ui.Button(
                                "Activar consulta directa…",
                                "Revisar y autorizar la consulta de cuotas mediante la sesión de Desktop",
                                ShowClaudeDirectConsent,
                                true
                            )
                        );
                    }
                    options.Children.Add(
                        Ui.Text(
                            "La integración depende de interfaces internas de Claude que pueden cambiar. Brisa indica los fallos sin reemplazarlos por porcentajes inventados.",
                            11,
                            Ui.MutedColor
                        )
                    );
                }
                else if (settings.ClaudeSource == ClaudeSource.Code)
                {
                    options.Children.Add(
                        Ui.Text(
                            "Brisa recibe la cuota del plan que Claude Code entrega a statusLine. Se actualiza al usar Claude Code y puede incluir los reinicios.",
                            12,
                            Ui.MutedColor
                        )
                    );
                    options.Children.Add(
                        Ui.Button(
                            "Configurar puente de Claude Code",
                            "Configurar puente de Claude Code",
                            ShowClaudeSetup,
                            true
                        )
                    );
                }
                if (settings.ClaudeSource != ClaudeSource.Off)
                    options.Children.Add(
                        Ui.Button(
                            "Desconectar de Brisa",
                            "Desactivar la lectura de cuotas de Claude",
                            () => SelectSource(ClaudeSource.Off)
                        )
                    );
                options.Children.Add(
                    Ui.Button("Abrir uso de Claude", "Abrir uso oficial de Claude", () =>
                        windowServices.Launch("https://claude.ai/settings/usage")
                    )
                );
            }
        }
        var actionsHost = new Grid();
        body.Children.Add(actionsHost);
        (bool Enabled, ClaudeSource Source, bool Direct)? renderedOptions = null;
        Button? refresh = null;
        Button? history = null;
        void BuildActions(bool enabled)
        {
            var actions = new List<FrameworkElement>();
            refresh = null;
            if (enabled)
            {
                refresh = Ui.Button(
                    id == WidgetIds.Claude
                    && !(
                        settings.ClaudeSource == ClaudeSource.Desktop
                        && settings.ClaudeDesktopDirect
                    )
                        ? "Comprobar lectura"
                        : "Actualizar cuotas",
                    "Actualizar lectura de " + (id == WidgetIds.Claude ? "Claude" : "Codex"),
                    () => _ = RefreshUsageAsync(true, id)
                );
                actions.Add(refresh);
            }
            history = Ui.Button("Historial y avisos", "Historial y avisos de cuota", () =>
                ShowUsageHistory(id)
            );
            actions.Add(history);
            actionsHost.Children.Clear();
            actionsHost.Children.Add(ChoiceUi.Group(actions.Count, actions));
        }
        body.Children.Add(
            new Expander
            {
                Header = "Conexión y opciones",
                Content = options,
                IsExpanded = snapshot.Windows.Count == 0,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            }
        );
        panels.ShowLivePage(
            new(
                id,
                id == WidgetIds.Claude ? "Tu plan de Claude" : "Tu plan de ChatGPT",
                id == WidgetIds.Claude ? "CLAUDE · LÍMITES DEL PLAN" : "CHATGPT · CODEX",
                body,
                Update
            )
        );

        void Update()
        {
            bool currentlyEnabled =
                id == WidgetIds.Chatgpt
                    ? settings.CodexEnabled
                    : settings.ClaudeSource != ClaudeSource.Off;
            var mode = (
                currentlyEnabled,
                id == WidgetIds.Claude ? settings.ClaudeSource : ClaudeSource.Off,
                id == WidgetIds.Claude && settings.ClaudeDesktopDirect
            );
            if (renderedOptions != mode)
            {
                var previousFocus = body.XamlRoot is { } root
                    ? FocusManager.GetFocusedElement(root) as Button
                    : null;
                bool focusInOptions =
                    previousFocus != null && options.Children.Contains(previousFocus);
                bool focusInActions =
                    previousFocus != null && (previousFocus == refresh || previousFocus == history);
                var focusName = focusInOptions
                    ? AutomationProperties.GetName(previousFocus!)
                    : null;
                renderedOptions = mode;
                BuildOptions();
                BuildActions(currentlyEnabled);
                if (focusInOptions)
                {
                    var buttons = options.Children.OfType<Button>();
                    var next = buttons.FirstOrDefault(b =>
                        AutomationProperties.GetName(b) == focusName
                    ) ?? buttons.FirstOrDefault();
                    (next ?? history)?.Focus(FocusState.Programmatic);
                }
                else if (focusInActions)
                    history?.Focus(FocusState.Programmatic);
            }
            var now = DateTimeOffset.Now;
            var current = data[id].WithFreshness(now);
            SetUsageText(stateLabel, Status(current.State));
            SetUsageText(message, UsageNoticeText.Describe(current));
            message.Visibility =
                current.State == ConnectionState.Connected
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            while (rows.Count < current.Windows.Count)
                AddQuotaRow(current.Windows[rows.Count], current.IsPreviousReading);
            while (rows.Count > current.Windows.Count)
            {
                quotas.Children.RemoveAt(rows.Count - 1);
                rows.RemoveAt(rows.Count - 1);
            }
            quotaCard.Visibility = rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            for (int i = 0; i < rows.Count; i++)
            {
                var (title, number, meter, reset) = rows[i];
                var window = current.Windows[i];
                SetUsageText(title, QuotaShortLabel(window));
                SetUsageText(number, $"{window.UsedPercent:0}%");
                meter.Set(
                    window.UsedPercent,
                    current.IsPreviousReading ? Ui.MutedColor : UsageInk(id, window.UsedPercent)
                );
                SetUsageText(
                    reset,
                    window.ResetsAt.HasValue
                        ? window.Expired(now)
                            ? "Esta ventana ya venció. Actualiza para conocer la cuota."
                            : "Se restablece "
                                + window.DisplayReset!.Value.LocalDateTime.ToString(
                                    "ddd d MMM, HH:mm",
                                    System.Globalization.CultureInfo.GetCultureInfo("es-ES")
                                )
                        : "Reinicio no facilitado por el proveedor"
                );
            }
            reading.Visibility = current.UpdatedAt.HasValue
                ? Visibility.Visible
                : Visibility.Collapsed;
            if (current.UpdatedAt is { } updated)
                SetUsageText(
                    reading,
                    $"{current.Source}\nÚltima lectura: {updated.LocalDateTime:dd/MM HH:mm:ss}"
                );
            if (refresh != null)
                refresh.IsEnabled = current.State != ConnectionState.Loading;
        }
    }

    static void SetUsageText(TextBlock label, string value)
    {
        if (label.Text != value)
            label.Text = value;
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
        body.Children.Add(
            Ui.Text(
                "Sólo se descifra en memoria la sesión de la cuenta local. El token se envía exclusivamente a https://api.anthropic.com/api/oauth/usage, mediante una consulta de lectura sin conversaciones. No se guarda en Brisa, no se renueva ni se copia a otros destinos. Se conserva únicamente el historial de porcentajes y reinicios.",
                13
            )
        );
        body.Children.Add(
            Ui.Text(
                "Puedes desactivarlo desde Usar sólo historial local o Desconectar de Brisa. No se cambia tu inicio de sesión en Claude.",
                12,
                Ui.MutedColor
            )
        );
        body.Children.Add(
            Ui.Button(
                "Autorizar consulta directa",
                "Autorizar el uso de la sesión de Desktop sólo para consultar cuotas",
                () =>
                {
                    settings.ClaudeSource = ClaudeSource.Desktop;
                    settings.ClaudeDesktopDirect = true;
                    data[WidgetIds.Claude] = UsageSnapshot.Empty(
                        WidgetIds.Claude,
                        "Consultando cuotas…"
                    );
                    preferences.Save();
                    data.ResetPoll();
                    _ = RefreshUsageAsync(true, WidgetIds.Claude);
                    ShowUsage(WidgetIds.Claude);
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

    async Task SelectCodexAsync()
    {
        var picker = new Windows.Storage.Pickers.FileOpenPicker();
        picker.FileTypeFilter.Add(".exe");
        try
        {
            var file = await windowServices.PickForPanel(picker, () =>
                picker.PickSingleFileAsync()
            );
            if (file == null)
                return;
            if (!file.Name.Equals("codex.exe", StringComparison.OrdinalIgnoreCase))
            {
                panels.ShowMessage(
                    "Selecciona Codex",
                    "Elige el archivo codex.exe de tu instalación de Codex CLI."
                );
                return;
            }
            settings.CodexExecutable = file.Path;
            preferences.Save();
            ShowUsage(WidgetIds.Chatgpt);
        }
        catch (Exception error)
            when (error
                    is IOException
                        or UnauthorizedAccessException
                        or InvalidOperationException
                        or System.Runtime.InteropServices.COMException
            )
        {
            panels.ShowMessage(
                "No se pudo seleccionar",
                "Inténtalo de nuevo desde el widget de ChatGPT."
            );
        }
    }

    public void ShowClaudeSetup()
    {
        string bridge = System
            .IO.Path.Combine(AppContext.BaseDirectory, "bridge", "BrisaBridge.exe")
            .Replace('\\', '/');
        string directory = directoryPath.Replace('\\', '/');
        string command = $"\"{bridge}\" --data-dir \"{directory}\"";
        string snippet = JsonSerializer.Serialize(
            new { statusLine = new { type = "command", command } },
            SharedJsonOptions.Indented
        );
        var body = Ui.Stack(12);
        body.Children.Add(
            Ui.Text(
                "1. Ten Claude Code instalado e inicia sesión en él.\n2. Añade la propiedad statusLine de abajo a tu archivo .claude/settings.json. Conserva las demás propiedades.\n3. Usa Claude Code y vuelve al dock: la cuota llegará al puente local.",
                13
            )
        );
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
        body.Children.Add(
            Ui.Button(
                "Copiar configuración",
                "Copiar configuración del puente",
                () =>
                {
                    var data = new DataPackage();
                    data.SetText(snippet);
                    Clipboard.SetContent(data);
                },
                true
            )
        );
        body.Children.Add(
            Ui.Button("Abrir documentación de Claude", "Abrir documentación de statusLine", () =>
                windowServices.Launch("https://code.claude.com/docs/en/statusline")
            )
        );
        body.Children.Add(
            Ui.Text(
                "El puente guarda sólo porcentajes y reinicios en este PC. No recibe claves ni guarda el resto de los datos de la sesión.",
                12,
                Ui.MutedColor
            )
        );
        panels.ShowPage(
            PageIds.ClaudeSetup,
            "Conectar Claude",
            "PUENTE LOCAL · CONFIGURACIÓN VOLUNTARIA",
            body
        );
    }
}
