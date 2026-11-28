using System.IO;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Brisa.WinUI;

internal sealed partial class UsageService
{
    internal static string UsageInk(string id, double percent) =>
        ProviderPresentation.Ink(id, percent, previous: false);

    /// <summary>Whether the provider has a source the user connected (or did not turn off).</summary>
    bool Enabled(string id) =>
        id == WidgetIds.Chatgpt ? settings.CodexEnabled : settings.ClaudeSource != ClaudeSource.Off;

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
        var layout = Ui.Stack(9, true);
        layout.VerticalAlignment = VerticalAlignment.Center;
        layout.Children.Add(UsageLogo(id));
        var info = Ui.Stack(2);
        info.Width = 164;
        var (title, marker) = QuotaTitle.Create(UsageText.ProviderName(id), 11);
        title.Height = 15;
        info.Children.Add(title);
        var line = Ui.Text("", 10, Ui.MutedColor);
        line.TextWrapping = TextWrapping.NoWrap;
        line.TextTrimming = TextTrimming.CharacterEllipsis;
        info.Children.Add(line);
        var rows = new QuotaRowList(QuotaRowSize.Tile);
        info.Children.Add(rows.Host);
        layout.Children.Add(info);
        var tile = tiles.Tile(
            layout,
            id == WidgetIds.Claude ? "Claude · uso del plan" : "ChatGPT · límites de Codex",
            open,
            226
        );
        tile.Padding = new Thickness(6, 2, 6, 2);
        var description = new TileDescription(tile);
        int limit = id == WidgetIds.Claude ? 3 : 2;
        UsageSnapshot? shown = null;
        bool shownEnabled = false;
        DateTimeOffset redrawAt = default;
        void Update()
        {
            var now = time.GetLocalNow();
            var snapshot = data[id];
            bool enabled = Enabled(id);
            // Ticks run every second; redraw only for a new snapshot, a setting change or when
            // an age, countdown or freshness boundary is reached.
            if (ReferenceEquals(shown, snapshot) && shownEnabled == enabled && now < redrawAt)
                return;
            shown = snapshot;
            shownEnabled = enabled;
            redrawAt = QuotaDisplay.NextChange(snapshot, now);
            var state = QuotaDisplay.StateOf(snapshot, now);
            bool reading = state is QuotaDisplayState.Current or QuotaDisplayState.Previous;
            bool previous = state == QuotaDisplayState.Previous;
            string mark = previous ? UsageText.PreviousMarker(snapshot, now) : "";
            if (marker.Text != mark)
                marker.Text = mark;
            SetUsageText(
                line,
                reading ? "" : UsageText.TileLine(id, state, enabled, snapshot.Notice)
            );
            line.Visibility = reading ? Visibility.Collapsed : Visibility.Visible;
            rows.Update(id, reading ? snapshot.Windows.Take(limit).ToArray() : [], previous, now);
            description.Set(UsageText.TileDescription(id, snapshot, enabled, now));
        }
        return (tile, Update);
    }

    public void ShowUsage(string id)
    {
        var now = time.GetLocalNow();
        var snapshot = data[id];
        var initialState = QuotaDisplay.StateOf(snapshot, now);
        var body = Ui.Stack(12);
        var identity = Ui.Stack(10, true);
        identity.Children.Add(UsageLogo(id));
        var identityText = Ui.Stack(3);
        identityText.Children.Add(Ui.Text(UsageText.ProviderName(id), 18, bold: true));
        var stateLabel = new QuotaStateLabel();
        identityText.Children.Add(stateLabel.Root);
        identity.Children.Add(identityText);
        body.Children.Add(identity);
        var message = Ui.Text("", 12, Ui.MutedColor);
        body.Children.Add(message);
        var inlineHost = new Grid();
        body.Children.Add(inlineHost);
        var rows = new QuotaRowList(QuotaRowSize.Panel);
        var quotaCard = Ui.Card(rows.Host);
        body.Children.Add(quotaCard);
        var reading = Ui.Text("", 11, Ui.MutedColor);
        body.Children.Add(reading);
        var options = Ui.Stack(12);
        TextBlock? codexPath = null;
        var actionsHost = new Grid();
        body.Children.Add(actionsHost);
        var expander = new Expander
        {
            Header = "Conexión y opciones",
            Content = options,
            // Claude keeps its single connection action above; the options stay folded.
            IsExpanded =
                id != WidgetIds.Claude
                && initialState is not (QuotaDisplayState.Current or QuotaDisplayState.Previous),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        // Expand once when the connection needs attention, unless the user chose otherwise.
        bool settingExpander = false;
        bool userToggled = false;
        bool autoExpanded = id == WidgetIds.Claude || expander.IsExpanded;
        expander.Expanding += (_, _) => userToggled |= !settingExpander;
        expander.Collapsed += (_, _) => userToggled |= !settingExpander;
        body.Children.Add(expander);

        void SelectSource(ClaudeSource source)
        {
            // Choosing the source already in use keeps its reading and only checks it again.
            if (settings.ClaudeSource == source)
            {
                _ = RefreshUsageAsync(true, WidgetIds.Claude);
                return;
            }
            UseSource(source);
        }

        void UseSource(ClaudeSource source)
        {
            settings.ClaudeSource = source;
            claudeStep = ClaudeConnectStep.None;
            data[id] = UsageSnapshot.Empty(
                id,
                source == ClaudeSource.Off ? "Lectura de Claude desactivada." : ""
            );
            // A chosen source either gets its reading or, within a bounded time, its reason.
            if (source != ClaudeSource.Off)
                data.BeginClaudeConnect();
            data.ResetPoll();
            preferences.Save();
            work.Refresh();
            Update();
            _ = RefreshUsageAsync(true, WidgetIds.Claude);
        }

        Button SourceButton(ClaudeSource source, string selectedText, string text, string name)
        {
            bool selected = settings.ClaudeSource == source;
            var button = Ui.Button(
                selected ? selectedText : text,
                name + (selected ? ", seleccionado" : ""),
                () => SelectSource(source)
            );
            if (selected)
            {
                button.BorderThickness = new Thickness(2);
                button.BorderBrush = Ui.TextBrush(Ui.Palette.EditingAccent);
            }
            return button;
        }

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
                            data[id] = UsageSnapshot.Empty(id, "");
                            preferences.Save();
                            work.Refresh();
                            Update();
                        })
                    );
                }
                codexPath = Ui.Text("", 11, Ui.MutedColor);
                codexPath.IsTextSelectionEnabled = true;
                options.Children.Add(codexPath);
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
                options.Children.Add(Ui.Text("ELEGIR OTRA FUENTE", 11, Ui.MutedColor, true));
                options.Children.Add(
                    Ui.Text(
                        "Conectar Claude elige la fuente por ti. Puedes fijar una aquí.",
                        12,
                        Ui.MutedColor
                    )
                );
                options.Children.Add(
                    SourceButton(
                        ClaudeSource.Desktop,
                        "✓ Usando Claude Desktop",
                        "Usar Claude Desktop",
                        "Leer cuotas del historial local de Claude Desktop"
                    )
                );
                options.Children.Add(
                    SourceButton(
                        ClaudeSource.Code,
                        "✓ Usando Claude Code",
                        "Usar Claude Code",
                        "Leer cuotas del puente de Claude Code"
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
                                    UseSource(ClaudeSource.Desktop);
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
                                ShowClaudeDirectConsent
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
                            ShowClaudeSetup
                        )
                    );
                }
                if (settings.ClaudeSource != ClaudeSource.Off)
                    options.Children.Add(
                        Ui.Button(
                            "Desconectar de Brisa",
                            "Desactivar la lectura de cuotas de Claude",
                            () => UseSource(ClaudeSource.Off)
                        )
                    );
                options.Children.Add(
                    Ui.Button("Abrir uso de Claude", "Abrir uso oficial de Claude", () =>
                        windowServices.Launch("https://claude.ai/settings/usage")
                    )
                );
            }
        }

        // The next required step, shown once as the only accent button of the page.
        UsageNotice? inlineNotice = null;
        void BuildInline(UsageNotice notice)
        {
            if (inlineNotice == notice)
                return;
            inlineNotice = notice;
            inlineHost.Children.Clear();
            Button? step = notice switch
            {
                UsageNotice.CodeBridgeMissing
                    when id == WidgetIds.Claude && settings.ClaudeSource == ClaudeSource.Code =>
                // Named as the next step: the options below keep their own button with the
                // plain name.
                Ui.Button(
                    "Configurar puente",
                    "Siguiente paso: configurar puente de Claude Code",
                    ShowClaudeSetup,
                    true
                ),
                UsageNotice.CodexExecutableMissing when id == WidgetIds.Chatgpt => Ui.ButtonAsync(
                    "Elegir codex.exe…",
                    "Elegir ejecutable de Codex",
                    SelectCodexAsync,
                    true
                ),
                _ => null,
            };
            if (step != null)
                inlineHost.Children.Add(step);
            inlineHost.Visibility = step == null ? Visibility.Collapsed : Visibility.Visible;
        }

        Button? refresh = null;
        RefreshAction? refreshAction = null;
        Button? history = null;
        bool refreshing = false;

        void BuildActions(bool enabled)
        {
            var actions = new List<FrameworkElement>();
            refresh = null;
            refreshAction = null;
            if (enabled)
            {
                var action = new RefreshAction(
                    id == WidgetIds.Claude
                    && !(
                        settings.ClaudeSource == ClaudeSource.Desktop
                        && settings.ClaudeDesktopDirect
                    )
                        ? "Comprobar lectura"
                        : "Actualizar cuotas",
                    "Actualizar lectura de " + (id == WidgetIds.Claude ? "Claude" : "Codex"),
                    () => RefreshUsageAsync(true, id),
                    () =>
                    {
                        refreshing = refreshAction?.Running == true;
                        Update();
                    },
                    false
                );
                refreshAction = action;
                refresh = action.Button;
                actions.Add(refresh);
            }
            history = Ui.Button("Historial y avisos", "Historial y avisos de cuota", () =>
                ShowUsageHistory(id)
            );
            actions.Add(history);
            actionsHost.Children.Clear();
            actionsHost.Children.Add(ChoiceUi.Group(actions.Count, actions));
        }

        // Claude: one guided connection instead of a choice of sources. The primary button is
        // created once so the page can focus it and so it keeps focus while a search runs.
        Button? connectButton =
            id == WidgetIds.Claude
                ? Ui.ButtonAsync("Conectar Claude", "Conectar Claude", ConnectClaudeAsync, true)
                : null;
        var connectHint = Ui.Text(
            "Brisa busca tu cuota en este equipo: primero en Claude Code y, si no, en Claude Desktop.",
            11,
            Ui.MutedColor
        );
        ClaudeConnectStep? builtStep = null;
        Button? busyButton = null;
        string busyIdle = "";
        string busyName = "";
        bool? builtBusy = null;

        bool FocusWithin(UIElement root)
        {
            if (body.XamlRoot is not { } xamlRoot)
                return false;
            for (
                var element = FocusManager.GetFocusedElement(xamlRoot) as DependencyObject;
                element != null;
                element = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(element)
            )
                if (ReferenceEquals(element, root))
                    return true;
            return false;
        }

        void BuildClaudeConnect(QuotaDisplayState state)
        {
            bool show = state is not (QuotaDisplayState.Current or QuotaDisplayState.Previous);
            if (!show)
            {
                if (inlineHost.Visibility == Visibility.Visible)
                {
                    // A reading arrived: keep keyboard focus on the page.
                    bool hadFocus = FocusWithin(inlineHost);
                    inlineHost.Visibility = Visibility.Collapsed;
                    if (hadFocus && history != null)
                        Ui.FocusSoon(history);
                }
                return;
            }
            inlineHost.Visibility = Visibility.Visible;
            var step = claudeStep;
            if (builtStep != step)
            {
                bool hadFocus = FocusWithin(inlineHost);
                builtStep = step;
                builtBusy = null;
                inlineHost.Children.Clear();
                (connectButton!.Parent as Panel)?.Children.Remove(connectButton);
                (connectHint.Parent as Panel)?.Children.Remove(connectHint);
                var box = Ui.Stack(8);
                if (ClaudeStepButton(step) is { } stepButton)
                {
                    box.Children.Add(Ui.Text(UsageText.ClaudeConnectStep(step), 12));
                    box.Children.Add(stepButton);
                    var again = Ui.ButtonAsync(
                        "Volver a comprobar",
                        "Volver a buscar la cuota de Claude en este equipo",
                        ConnectClaudeAsync
                    );
                    box.Children.Add(again);
                    busyButton = again;
                    busyIdle = "Volver a comprobar";
                    busyName = AutomationProperties.GetName(again);
                    if (hadFocus)
                        Ui.FocusSoon(stepButton);
                }
                else
                {
                    box.Children.Add(connectButton);
                    box.Children.Add(connectHint);
                    busyButton = connectButton;
                    busyIdle = "Conectar Claude";
                    busyName = "Conectar Claude";
                    if (hadFocus)
                        Ui.FocusSoon(connectButton);
                }
                inlineHost.Children.Add(box);
            }
            // While a search runs the same button stays focusable and says so; a second press
            // is ignored.
            bool busy = claudeConnecting || state == QuotaDisplayState.Loading;
            if (builtBusy != busy && busyButton != null)
            {
                builtBusy = busy;
                if (busyButton.Content is TextBlock label)
                    label.Text = busy ? "Buscando tu cuota…" : busyIdle;
                AutomationProperties.SetName(
                    busyButton,
                    busy ? "Buscando la cuota de Claude" : busyName
                );
            }
        }

        (bool Enabled, ClaudeSource Source, bool Direct, string? Executable)? renderedOptions =
            null;
        UsageSnapshot? shown = null;
        (ClaudeConnectStep, bool)? shownConnect = null;
        DateTimeOffset redrawAt = default;
        QuotaDisplayState? shownState = initialState;
        bool shownRefreshing = false;

        // A source that has not been read yet starts its bounded wait: a reading or a reason.
        if (
            id == WidgetIds.Claude
            && Enabled(id)
            && !data.ClaudeConnectWaiting
            && ClaudeConnection.Pending(data[id])
        )
            data.BeginClaudeConnect();
        bool offersConnect =
            id == WidgetIds.Claude
            && QuotaDisplay.StateOf(data[id], now)
                is not (QuotaDisplayState.Current or QuotaDisplayState.Previous);
        var page = new LiveDockPage(
            id,
            id == WidgetIds.Claude ? "Tu plan de Claude" : "Tu plan de ChatGPT",
            id == WidgetIds.Claude ? "CLAUDE · LÍMITES DEL PLAN" : "CHATGPT · CODEX",
            body,
            Update,
            InitialFocus: offersConnect ? connectButton : null
        );
        // Opening the options or gaining a row grows the panel instead of hiding content.
        LivePageLayout.FollowHeight(panels, page, body);
        panels.ShowLivePage(page);

        void Update()
        {
            bool currentlyEnabled = Enabled(id);
            var mode = (
                currentlyEnabled,
                id == WidgetIds.Claude ? settings.ClaudeSource : ClaudeSource.Off,
                id == WidgetIds.Claude && settings.ClaudeDesktopDirect,
                id == WidgetIds.Chatgpt ? settings.CodexExecutable : null
            );
            bool rebuilt = renderedOptions != mode;
            if (rebuilt)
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
                    var buttons = options.Children.OfType<Button>().ToList();
                    // A source button changes its name when selected: match the name stem.
                    var next = buttons.FirstOrDefault(b =>
                        AutomationProperties.GetName(b) == focusName
                    )
                        ?? buttons.FirstOrDefault(b =>
                            focusName != null
                            && AutomationProperties
                                .GetName(b)
                                .StartsWith(
                                    focusName.Replace(", seleccionado", ""),
                                    StringComparison.Ordinal
                                )
                        )
                        ?? buttons.FirstOrDefault();
                    if (next != null || history != null)
                        Ui.FocusSoon((next ?? history)!);
                }
                else if (focusInActions && history != null)
                    Ui.FocusSoon(history);
            }
            var now = time.GetLocalNow();
            var current = data[id];
            if (
                !rebuilt
                && ReferenceEquals(shown, current)
                && shownRefreshing == refreshing
                && shownConnect == (claudeStep, claudeConnecting)
                && now < redrawAt
            )
                return;
            shown = current;
            shownRefreshing = refreshing;
            shownConnect = (claudeStep, claudeConnecting);
            redrawAt = QuotaDisplay.NextChange(current, now);
            var state = QuotaDisplay.StateOf(current, now);
            bool previous = state == QuotaDisplayState.Previous;
            stateLabel.Set(state, UsageText.Status(id, state, currentlyEnabled, current.Notice));
            string text = UsageText.Message(current, currentlyEnabled, now);
            SetUsageText(message, text);
            message.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (id == WidgetIds.Claude)
            {
                // A reading clears the step the last connection left.
                if (state is QuotaDisplayState.Current or QuotaDisplayState.Previous)
                    claudeStep = ClaudeConnectStep.None;
                BuildClaudeConnect(state);
            }
            else
                BuildInline(current.Notice);
            if (codexPath != null)
                SetUsageText(
                    codexPath,
                    "codex.exe: "
                        + (
                            !string.IsNullOrWhiteSpace(settings.CodexExecutable)
                                ? settings.CodexExecutable
                            : current.Notice == UsageNotice.CodexExecutableMissing ? "no encontrado"
                            : "detectado automáticamente"
                        )
                );
            bool hasReading = state is QuotaDisplayState.Current or QuotaDisplayState.Previous;
            rows.Update(id, hasReading ? current.Windows : [], previous, now);
            quotaCard.Visibility = rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            reading.Visibility = current.UpdatedAt.HasValue
                ? Visibility.Visible
                : Visibility.Collapsed;
            if (current.UpdatedAt is { } updated)
                SetUsageText(
                    reading,
                    (id == WidgetIds.Claude ? ClaudeReadingSource(current) : current.Source)
                        + "\nÚltima lectura "
                        + UsageText.Reading(updated, now)
                );
            if (refresh != null)
                refresh.IsEnabled = !refreshing && current.State != ConnectionState.Loading;
            if (
                shownState != state
                && state
                    is QuotaDisplayState.Error
                        or QuotaDisplayState.Unavailable
                        or QuotaDisplayState.Disconnected
                && !autoExpanded
                && !userToggled
                && !expander.IsExpanded
            )
            {
                autoExpanded = true;
                settingExpander = true;
                expander.IsExpanded = true;
                settingExpander = false;
            }
            shownState = state;
        }
    }

    /// <summary>
    /// Where a Claude reading comes from, in plain words. Review fixtures say their readings are
    /// samples whatever source is chosen.
    /// </summary>
    string ClaudeReadingSource(UsageSnapshot snapshot) =>
        UsageText.ClaudeSourceLine(settings.ClaudeSource, settings.ClaudeDesktopDirect) switch
        {
            "" => snapshot.Source,
            var line when LaunchOptions.Current.ReviewFixtures => line + " · datos de ejemplo",
            var line => line,
        };

    static void SetUsageText(TextBlock label, string value)
    {
        if (label.Text != value)
            label.Text = value;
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
}
