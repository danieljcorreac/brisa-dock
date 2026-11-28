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
