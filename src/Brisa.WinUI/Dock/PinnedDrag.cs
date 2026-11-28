using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Brisa.WinUI;

public sealed partial class MainWindow
{
    bool draggingPinned;
    readonly List<(Button Tile, string? App, string? Group)> pinnedTargets = [];
    (Button Tile, string App, Action Activate)? pinnedSource;
    double pinnedOrigin;
    uint pinnedPointer;

    // Drop feedback while dragging a pinned shortcut: the target under the pointer is outlined
    // and its tooltip says what releasing does; the source is lifted and faded.
    Button? dropTarget;
    object? dropTargetTip;
    ToolTip? dropHint;
    Brush? dropTargetBorder;
    Thickness dropTargetThickness;

    (Button Tile, string? App, string? Group) PinnedTargetAt(
        Windows.Foundation.Point point,
        Button source
    ) =>
        pinnedTargets.FirstOrDefault(t =>
        {
            if (t.Tile == source || t.Tile.XamlRoot == null)
                return false;
            var position = t.Tile.TransformToVisual(row).TransformPoint(new(0, 0));
            return point.X >= position.X
                && point.X <= position.X + t.Tile.ActualWidth
                && point.Y >= position.Y
                && point.Y <= position.Y + t.Tile.ActualHeight;
        });

    void ShowDropTarget((Button Tile, string? App, string? Group) target, string source)
    {
        var action =
            target.Tile == null
                ? PinnedDropAction.None
                : PinnedDrop.Decide(source, target.App, target.Group);
        var tile = action == PinnedDropAction.None ? null : target.Tile;
        if (tile == dropTarget)
            return;
        ClearDropTarget();
        if (tile == null)
            return;
        dropTarget = tile;
        dropTargetBorder = tile.BorderBrush;
        dropTargetThickness = tile.BorderThickness;
        tile.BorderBrush = Ui.HighlightBrush();
        tile.BorderThickness = new Thickness(2);
        dropTargetTip = ToolTipService.GetToolTip(tile);
        string group =
            target.Group == null
                ? ""
                : settings.AppGroups.FirstOrDefault(g => g.Id == target.Group)?.Name ?? "";
        dropHint = new ToolTip
        {
            Content =
                action == PinnedDropAction.AddToGroup
                    ? (
                        group.Length > 0
                            ? "Soltar para añadir a " + group
                            : "Soltar para añadir al grupo"
                    )
                    : "Soltar para agrupar",
        };
        ToolTipService.SetToolTip(tile, dropHint);
        dropHint.IsOpen = true;
    }

    void ClearDropTarget()
    {
        if (dropTarget is { } tile)
        {
            if (dropHint != null)
                dropHint.IsOpen = false;
            ToolTipService.SetToolTip(tile, dropTargetTip);
            tile.BorderBrush = dropTargetBorder;
            tile.BorderThickness = dropTargetThickness;
        }
        dropTarget = null;
        dropTargetTip = null;
        dropHint = null;
        dropTargetBorder = null;
    }

    /// <summary>Lifts and fades the dragged tile, or puts it back; instant with reduced motion.</summary>
    static void LiftPinned(Button tile, bool lifted, Edge edge)
    {
        // Dock tiles already use a render transform for hover and press, which rules out the
        // composition Translation property: lift through the same transform.
        if (tile.RenderTransform is CompositeTransform transform)
            Ui.Animate(
                transform,
                "TranslateY",
                !lifted ? 0
                    : edge == Edge.Top ? 4
                    : -4,
                140
            );
        Ui.Animate(tile, "Opacity", lifted ? .55 : 1, 140);
    }

    void SetupPinnedDrag()
    {
        row.AddHandler(
            UIElement.PointerMovedEvent,
            new PointerEventHandler(
                (_, args) =>
                {
                    if (pinnedSource is not { } source || args.Pointer.PointerId != pinnedPointer)
                        return;
                    var point = args.GetCurrentPoint(row).Position;
                    if (!draggingPinned && Math.Abs(point.X - pinnedOrigin) >= 6)
                    {
                        draggingPinned = true;
                        LiftPinned(source.Tile, true, settings.Edge);
                        dockBehavior?.Reveal();
                    }
                    if (draggingPinned)
                    {
                        ShowDropTarget(PinnedTargetAt(point, source.Tile), source.App);
                        args.Handled = true;
                    }
                }
            ),
            true
        );
        row.AddHandler(
            UIElement.PointerReleasedEvent,
            new PointerEventHandler(
                (_, args) =>
                {
                    if (pinnedSource is not { } source || args.Pointer.PointerId != pinnedPointer)
                        return;
                    bool moved = draggingPinned;
                    var target = PinnedTargetAt(args.GetCurrentPoint(row).Position, source.Tile);
                    ClearDropTarget();
                    if (moved)
                    {
                        LiftPinned(source.Tile, false, settings.Edge);
                        EndTileHover(source.Tile);
                    }
                    pinnedSource = null;
                    draggingPinned = false;
                    row.ReleasePointerCaptures();
                    args.Handled = true;
                    if (!moved)
                    {
                        DispatcherQueue.TryEnqueue(() =>
                        {
                            if (!closing)
                                source.Activate();
                        });
                        return;
                    }
                    var action =
                        target.Tile == null
                            ? PinnedDropAction.None
                            : PinnedDrop.Decide(source.App, target.App, target.Group);
                    if (action == PinnedDropAction.None)
                        return;
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        if (closing)
                            return;
                        if (action == PinnedDropAction.AddToGroup)
                        {
                            AppGroups.Assign(settings, source.App, target.Group);
                            Save();
                            BuildDock();
                        }
                        else
                            ShowGroupEditor(null, [source.App, target.App!]);
                    });
                }
            ),
            true
        );
        row.PointerCanceled += (_, args) =>
        {
            if (ReferenceEquals(args.OriginalSource, row))
                CancelPinnedDrag();
        };
        row.PointerCaptureLost += (_, args) =>
        {
            if (ReferenceEquals(args.OriginalSource, row))
                CancelPinnedDrag();
        };
    }

    void CancelPinnedDrag()
    {
        ClearDropTarget();
        if (pinnedSource is { } source && draggingPinned)
        {
            LiftPinned(source.Tile, false, settings.Edge);
            EndTileHover(source.Tile);
        }
        pinnedSource = null;
        draggingPinned = false;
    }

    void EnablePinnedDrag(Button tile, string? app, string? group, Action? activate = null)
    {
        pinnedTargets.Add((tile, app, group));
        if (app == null || activate == null)
            return;
        // A pen drags a shortcut like the mouse: its tip is precise and it hovers, so a stroke
        // that starts on a shortcut moves it instead of panning the dock. The dock's
        // ScrollViewer claims a contact when it lands, so the tile leaves the system
        // manipulation mode while a pen hovers over it (as the widget organizer does) and
        // returns to it for any other pointer. Touch keeps panning the dock; a tap opens and
        // press-and-hold opens the menu, which offers the same moves.
        void FollowPointer(PointerRoutedEventArgs args, bool over) =>
            tile.ManipulationMode =
                over
                && args.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Pen
                && !settings.DockLocked
                && !editingDock
                    ? ManipulationModes.TranslateX | ManipulationModes.TranslateY
                    : ManipulationModes.System;
        tile.PointerEntered += (_, args) => FollowPointer(args, true);
        tile.PointerExited += (_, args) => FollowPointer(args, false);
        // Press-and-hold (touch or pen) opens the menu while the contact is still down; lifting
        // it afterwards must not also open the shortcut.
        tile.ContextRequested += (_, _) =>
        {
            if (pinnedSource is not { } source || source.Tile != tile || draggingPinned)
                return;
            CancelPinnedDrag();
            row.ReleasePointerCaptures();
        };
        tile.AddHandler(
            UIElement.PointerPressedEvent,
            new PointerEventHandler(
                (_, args) =>
                {
                    if (
                        settings.DockLocked
                        || editingDock
                        || !args.GetCurrentPoint(tile).Properties.IsLeftButtonPressed
                    )
                        return;
                    tile.ReleasePointerCaptures();
                    if (!row.CapturePointer(args.Pointer))
                        return;
                    pinnedSource = (tile, app, activate);
                    pinnedPointer = args.Pointer.PointerId;
                    pinnedOrigin = args.GetCurrentPoint(row).Position.X;
                    args.Handled = true;
                }
            ),
            true
        );
    }
}
