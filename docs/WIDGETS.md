# Dock widgets

Widget additions need a scoped product decision. Until one is approved, use fixture-only examples to experiment. Keep persisted IDs stable.

## Composition

`WidgetDeclarations.cs` groups registrations by feature domain. Each entry contains its gallery order, descriptor and WinUI factory. Core builds the settings catalog from the descriptors and sorts by gallery order; WinUI compiles the same declarations with factory bindings enabled. There is no reflection discovery. Add the implementation in its feature folder and add one registration entry to its domain. Keep persisted IDs and existing gallery positions stable.

Catalog names, descriptions and category labels use the neutral Spanish resource at `src/Brisa.Core/Strings/es/WidgetCatalog.resw`. Add catalog text there, keyed by stable widget or category ID, instead of embedding it in the factory. Existing panel text remains in the feature until migrated separately.

The domain entry is the only registration for a new widget. The implementation and its resource entries are still separate: the gallery, factories, and settings validation do not require additional lists. Use a constant for the ID if other code needs to reference it, for example to support a default layout or a widget-specific page.

`IDockWidget.BuildTile` receives a guarded panel callback. Pass it to the shared tile button instead of calling `OpenPanel` from the button directly. The registry calls activation after the first successful build and deactivation when a rebuild removes the widget. Rebuilds can replace the tile without deactivating a widget that remains registered and displayed. Drop references to the old controls and release widget-only subscriptions on deactivation. Keep work that must outlive the tile, such as reminders, in its owning feature.

Scheduled ticks respect `TickInterval`; explicit refresh can run immediately. Do not query services from a rendering tick, write settings when nothing changed, or write new control values if the visible value is unchanged. Register widget-only background work once and gate it by actual widget demand. A tile construction failure produces a neutral placeholder; three consecutive tick failures suspend that widget's ticks until a rebuild.

Use the shared `Ui`, `QuotaMeter` and panel navigation helpers. Write user-facing text in Spanish and keep diagnostics in English. Provide accessible names, support keyboard invocation, and preserve reduced motion and high contrast. Prefer pure state helpers and fake clocks in Core tests. Do not move an existing widget's fields into `WidgetOptions`; for future options, use the typed accessors and call `IDockSettings.Save` after a real change. The dock sends this and session checkpoints through the same save queue.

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
```
