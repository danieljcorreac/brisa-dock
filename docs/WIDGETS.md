# Dock widgets

Widget additions need a scoped product decision. Until one is approved, use fixture-only examples to experiment. Keep persisted IDs stable.

## Composition

Each feature domain has a Core descriptor file in `src/Brisa.Core/Widgets` (for example `SystemWidgets.cs`) with one static `WidgetDescriptor` per widget: ID, gallery order, category key, glyph and width. `WidgetCatalog` lists the domains explicitly and sorts their descriptors by gallery order. There is no reflection discovery and no conditional compilation.

Each domain has one WinUI module in its feature folder (for example `Features/SystemMetrics/SystemMetricsModule.cs`). A module implements `IWidgetModule` and binds every descriptor of its domain to a factory with `registry.Add(descriptor, definition => ...)`. It receives the capability interfaces and features it needs through its constructor and is not part of `MainWindow`. The capabilities live in `Dock/DockCapabilities.cs` (`IDockSettings`, `IDockPanels`, `IDockNotifications`, `IDockWork`, `IDockWindow`, `IDockTiles`); the application library adds `IDockApplications`. Features that keep working without a tile (reminders, sessions, quota readings) are resident: they implement `IResidentFeature` and are created at startup, and must stay idle when they have nothing to do. Pass every other feature as an accessor (`Func<T>`) and resolve it inside the factory, so it is created only when its first tile is built. `MainWindow.RegisterWidgets` in `Dock/WidgetHost.cs` is the single composition point and lists the modules explicitly.

Catalog names, descriptions and category labels use the neutral Spanish resource at `src/Brisa.Core/Strings/es/WidgetCatalog.resw`. Add catalog text there, keyed by stable widget or category ID, instead of embedding it in the factory. Existing panel text remains in the feature until migrated separately.

Adding a widget touches four places: one descriptor in its Core domain file, the widget class in its feature folder, one `registry.Add` line in its domain module, and its `.Name` and `.Description` entries in the `.resw`. A new domain also adds its descriptor list to `WidgetCatalog.Domains` and its module to the composition point. `WidgetCatalogTests` pins the shipped order and presentation; `WidgetDomainTests` fails when a descriptor has no module registration or a module is not composed, and the app validates factory coverage at startup. Keep persisted IDs and existing gallery positions stable. Add the ID to `WidgetIds` if other code needs to reference it, for example to support a default layout or a widget-specific page.

`IDockWidget.BuildTile` receives a guarded panel callback. Pass it to the shared tile button instead of calling `OpenPanel` from the button directly. The registry calls activation after the first successful build and deactivation when a rebuild removes the widget. Rebuilds can replace the tile without deactivating a widget that remains registered and displayed. Drop references to the old controls and release widget-only subscriptions on deactivation. Keep work that must outlive the tile, such as reminders, in its owning feature.

Scheduled ticks respect `TickInterval`; explicit refresh can run immediately. Do not query services from a rendering tick, write settings when nothing changed, or write new control values if the visible value is unchanged. Register widget-only background work once and gate it by actual widget demand. A tile construction failure produces a neutral placeholder; three consecutive tick failures suspend that widget's ticks until a rebuild.

Use the shared `Ui`, `QuotaMeter` and panel navigation helpers. Write user-facing text in Spanish in the UI layer (Core returns codes or typed values; see `FailureText` and `CoreText`) and keep diagnostics in English. Provide accessible names, support keyboard invocation, and preserve reduced motion and high contrast. Prefer pure state helpers and fake clocks in Core tests; read time from the `now` passed to `Tick` or from an injected `TimeProvider`, never from `DateTime.Now`. Prefer events over polling when a source provides them, and keep any backup poll at a long interval that runs only while the tile or panel is active. Do not move an existing widget's fields into `WidgetOptions`; for future options, use the typed accessors and call `IDockSettings.Save` after a real change. The dock sends this and session checkpoints through the same save queue.

## Shared building blocks

Use these instead of writing local variants:

- **Cadence.** `IDockWidget.TickInterval` sets the scheduled cadence; widgets built on `UpdatingWidget` pass it to the base constructor (`UpdatingWidget(id, TimeSpan.FromSeconds(10))`). Use one second only for values that change every second.
- **Refreshing one tile.** After a feature changes data that only its own tile shows, call `IDockWork.RefreshWidget(id)`. `IDockWork.Refresh()` runs the whole dock tick and is for changes that affect several tiles. A live page is refreshed separately with `IDockPanels.RefreshLivePage(pageId)`.
- **Initial focus.** `IDockPanels.ShowPage(..., initialFocus: control)` and `LiveDockPage(..., InitialFocus: control)` focus that control when the page is newly opened, with programmatic focus so the keyboard focus visual appears only for keyboard users. Without it the close button is focused. Use it for the page's primary input (the search box, for example), not for destructive actions.
- **Live tile description.** `new TileDescription(tileButton).Set(text)` writes the current reading to the tile's help text and, when hover names are enabled (`Ui.HoverNames`), to its tooltip, only when the text changes. The accessible name stays the widget name. Example: "RAM 62 %, 19,8 de 31,8 GB".
- **Meters.** `QuotaMeter.Set(value, ink)` animates only visible changes from the displayed value; `Set(value, ink, animate: false)` snaps, for per-second readings. `MeterRing` (34 px in `CaptionedTile.AddRing`) shows whole percentages and animates only when the whole percentage changes; write the number inside it without the percent sign. Both take their decisions from Core `MeterMotion` and snap under `Ui.ReducedMotion` or when not loaded.
- **High contrast.** Create meter, ring and marker brushes with `Ui.MeterInk(color)`, `Ui.MeterTrackFill()`/`Ui.MeterTrackEdge()` and `Ui.MeterTrack()`, not `Ui.Brush`: they keep the theme colors normally. In high contrast the ink takes the system highlight color, a meter track the window color outlined in window text (Core `MeterContrast`), and guide lines the gray-text color. `QuotaMeter` and `MeterRing` already draw the outlined track; content tiles get a window-text outline.
- **Text and units.** Use Core `ByteFormat.Size/Rate(value, Ui.Spanish)` for sizes and rates, `ClockFormat.Time(time, twelveHour, seconds)` for clock text, `Ui.Spanish` for Spanish dates and decimal separators, and `TileTextFit.FontSize(text, size)` for value text in compact tiles (text longer than five characters shrinks).
- **Tile motion.** `IDockTiles.Tile` builds content tiles: they lift slightly on hover and scale to 0.97 while pressed. Icon magnification (`DockSettings.Magnification`) applies only to bare icon tiles. The rules live in Core `DockTileMotion`.

- **Page helpers.** `Ui.FocusSoon(control)` gives programmatic focus now or once the control is loaded, so focus survives a page rebuilt by an action. `LivePageLayout.FollowHeight(panels, page, body)` re-shows a live page after its body changes height (a list that grows or shrinks) so the panel keeps its anchor and fits its content.
- **Small animations.** `Ui.Crossfade(element)` (140 ms) marks content changed in place, `Ui.Pulse(element)` is one 220 ms scale pulse to mark a completion, and `Ui.Slide(element, fromX, fromY, ...)` slides and fades an element in with an optional stagger. All do nothing under `Ui.ReducedMotion` and before the element is loaded; none loops.

## Rules applied across the widgets

- **Motion.** Animate content, never the window or panel anchors. One short animation per event (120-220 ms, ease-out). Unchanged values and per-second counters never animate; quota bars do not restart for an identical percentage, and a newly available meter appears at its value instead of filling. State changes still happen instantly under reduced motion.
- **Accessibility.** Every control has a Spanish accessible name that includes its state ("en ejecución", values). Tiles expose live help text through `TileDescription`. Every action is reachable from the keyboard, and focus returns to a sensible control after an action (`Ui.FocusSoon`). Color is never the only cue and meters follow high contrast.
- **Undo for destructive actions.** Removing user data (a task, a note archive, a calendar event or occurrence, a stopwatch reset, an unpinned shortcut or ungrouped folder, an imported calendar) is applied at once and offers "Deshacer" in the panel instead of asking for confirmation first. Keep the undo target focusable and name it ("Deshacer archivar nota").
- **List and editor in one page.** The notes panel keeps its list and its editor in the same page (`PageIds.Notes`) and rebuilds the page to switch level, so the panel height follows. The content slides 150 ms in the direction of travel (none under reduced motion); Escape and the "Notas" back button return from the editor, Escape on the list still closes the panel, and focus lands on the row just edited. Row actions that rebuild the page run after the row menu has closed. Pure list logic (preview line, order, accent-insensitive search, the row that takes focus after a removal) lives in Core `NoteText` and `NoteEditing`.
- **Calendar reminders.** A timed event is announced from 15 minutes before its start until 2 minutes after it (`ReminderRules.CalendarLead` and `CalendarGrace`); an all-day event is announced once, on its first day, from 09:00. Events already under way beyond the grace period are not announced. Core decides what is due from an injected clock; WinUI only notifies.

Motion thresholds: meters and rings animate for 220 ms with ease-out (`MeterMotion.DurationMs`); meter changes under 0.5 percentage points or 1 pixel snap; unchanged values never animate; hover takes 130 ms in and 160 ms out and press feedback 90 ms.

## Example (documentation only)

This hypothetical local status tile is not registered. Its data callback reads a cached value, not a network or native API.

```csharp
internal sealed class ExampleWidget(
    IDockTiles tiles,
    IDockPanels panels,
    WidgetDefinition definition,
    Func<string> readCachedStatus
) : IDockWidget
{
    TextBlock? label;

    public string Id => definition.Id;
    public TimeSpan TickInterval => TimeSpan.FromSeconds(5);

    public FrameworkElement BuildTile(Action openPanel)
    {
        var text = Ui.Text(readCachedStatus(), 12);
        label = text;
        // Use the registry's guarded action and the existing tile geometry.
        return tiles.Tile(text, definition.Name, openPanel, definition.Width);
    }

    public void Tick(DateTimeOffset now)
    {
        if (label is not { } text)
            return;
        var next = readCachedStatus();
        if (text.Text != next)
            text.Text = next;
    }

    public void OpenPanel() =>
        panels.ShowPage(Id, definition.Name, "ESTADO", Ui.Text(readCachedStatus(), 14));

    public void Deactivate() => label = null;
    public void Dispose() => Deactivate();
}

// The matching line in the domain module's Register method:
// registry.Add(ExampleWidgets.Status, definition =>
//     new ExampleWidget(tiles, panels, definition, readCachedStatus));
```
