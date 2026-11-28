using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class DockTests
{
    [Fact]
    public void Computes_widget_drag_slots_and_edge_scroll()
    {
        var dragSlots = new[]
        {
            new DragSlot("wide", 0, 190),
            new DragSlot("small", 194, 64),
            new DragSlot("last", 262, 80),
        };
        Assert.True(
            WidgetDragMath.Destination(dragSlots, "wide", 400, 0) == 2
                && WidgetDragMath.Destination(dragSlots, "last", -30, 2) == 0,
            "Wide and narrow widgets can reach either end using their unclipped drag center"
        );
        Assert.True(
            WidgetDragMath.Destination(dragSlots, "wide", 229, 0) == 0
                && WidgetDragMath.Destination(dragSlots, "wide", 234, 0) == 1
                && WidgetDragMath.Destination(dragSlots, "wide", 223, 1) == 1
                && WidgetDragMath.Destination(dragSlots, "wide", 218, 1) == 0,
            "The drag midpoint margin prevents oscillation until the pointer crosses it"
        );
        var shiftedSlots = dragSlots.Select(slot => slot with { X = slot.X - 500 }).ToArray();
        Assert.True(
            WidgetDragMath.Destination(shiftedSlots, "wide", -100, 0) == 2
                && WidgetDragMath.Destination(dragSlots, "wide", double.NaN, 1) == 1,
            "Drag destination handles negative origins and invalid pointer readings"
        );
        double oneFrame = WidgetDragMath.ScrollOffset(400, 400, 50, 500, .016);
        double twoFrames = WidgetDragMath.ScrollOffset(
            400,
            400,
            WidgetDragMath.ScrollOffset(400, 400, 50, 500, .008),
            500,
            .008
        );
        Assert.True(
            Math.Abs(oneFrame - twoFrames) < .001 && oneFrame > 50,
            "Edge scrolling has a stable speed across frame rates"
        );
        Assert.True(
            WidgetDragMath.ScrollOffset(-20, 400, 2, 500, .016) == 0
                && WidgetDragMath.ScrollOffset(450, 400, 498, 500, .016) == 500
                && WidgetDragMath.ScrollOffset(200, 400, 50, 500, .016) == 50,
            "Edge scrolling stops at either boundary and stays still away from the edges"
        );
        Assert.True(
            WidgetDragMath.ScrollOffset(400, 400, 50, 500, 5) <= 82,
            "A delayed UI frame cannot produce a large scroll jump"
        );
    }

    [Fact]
    public void Fits_panels_on_a_short_secondary_monitor()
    {
        var shortWork = new PreviewRect(781, 2160, 1920, 550);
        var bottomDock = new PreviewRect(950, 2595, 1500, 103);
        var panelCases = (
            from dpi in new[] { 1d, 1.5, 2d }
            from size in new[] { .85, 1d, 1.15 }
            from wide in new[] { false, true }
            select PanelLayout.Fit(shortWork, bottomDock, dpi * size, wide, 1200, 2600)
        ).ToArray();
        Assert.True(
            panelCases.All(p =>
                p.X >= shortWork.X + 12
                && p.Y >= shortWork.Y + 12
                && p.X + p.Width <= shortWork.X + shortWork.Width - 12
                && p.Y + p.Height <= bottomDock.Y - 12
            ),
            "Panels fit above a bottom dock on a short secondary monitor at all three sizes and DPI scales"
        );
    }

    [Fact]
    public void Navigation_keeps_the_original_panel_anchor_after_dock_resize()
    {
        var navigationAnchor = new PanelAnchor();
        var anchorWork = new PreviewRect(0, 0, 1920, 1080);
        var originalDock = new PreviewRect(200, 960, 1500, 90);
        var smallerDock = new PreviewRect(450, 960, 1000, 90);
        var firstOptions = navigationAnchor.Place(
            anchorWork,
            originalDock,
            1,
            false,
            500,
            1650,
            false,
            true
        );
        var optionsAfterToggle = navigationAnchor.Place(
            anchorWork,
            smallerDock,
            1,
            false,
            500,
            null,
            true,
            false
        );
        var preferencesAfterBack = navigationAnchor.Place(
            anchorWork,
            smallerDock,
            1,
            false,
            650,
            1100,
            true,
            false
        );
        Assert.True(
            firstOptions.X == optionsAfterToggle.X && firstOptions.X == preferencesAfterBack.X,
            "Options keep their horizontal position after dock resize and back navigation"
        );
        Assert.True(
            PanelLayout.Fit(anchorWork, smallerDock, 1, false, 650).X != firstOptions.X,
            "Regression scenario would move the panel when using the rebuilt dock anchor"
        );
    }

    [Fact]
    public void Returning_from_a_wide_panel_restores_the_original_narrow_anchor()
    {
        var navigationAnchor = new PanelAnchor();
        var anchorWork = new PreviewRect(0, 0, 1920, 1080);
        var originalDock = new PreviewRect(200, 960, 1500, 90);
        var smallerDock = new PreviewRect(450, 960, 1000, 90);
        var firstOptions = navigationAnchor.Place(
            anchorWork,
            originalDock,
            1,
            false,
            500,
            1650,
            false,
            true
        );
        var wideNavigation = navigationAnchor.Place(
            anchorWork,
            smallerDock,
            1,
            true,
            650,
            null,
            true,
            false
        );
        var narrowReturn = navigationAnchor.Place(
            anchorWork,
            smallerDock,
            1,
            false,
            500,
            null,
            true,
            false
        );
        Assert.True(
            wideNavigation.X >= anchorWork.X
                && wideNavigation.X + wideNavigation.Width <= anchorWork.Width
                && narrowReturn.X == firstOptions.X,
            "Wide panels fit the monitor and return to the original narrow position"
        );
    }

    [Fact]
    public void Clicking_another_widget_starts_a_fresh_anchor()
    {
        var navigationAnchor = new PanelAnchor();
        var anchorWork = new PreviewRect(0, 0, 1920, 1080);
        var originalDock = new PreviewRect(200, 960, 1500, 90);
        var smallerDock = new PreviewRect(450, 960, 1000, 90);
        var firstOptions = navigationAnchor.Place(
            anchorWork,
            originalDock,
            1,
            false,
            500,
            1650,
            false,
            true
        );
        var differentWidget = navigationAnchor.Place(
            anchorWork,
            smallerDock,
            1,
            false,
            500,
            650,
            true,
            true
        );
        Assert.True(
            differentWidget.X != firstOptions.X && differentWidget.X == 445,
            "Clicking a different dock element starts a fresh panel anchor"
        );
    }

    [Fact]
    public void Reopening_a_panel_uses_its_new_opening_anchor()
    {
        var navigationAnchor = new PanelAnchor();
        var anchorWork = new PreviewRect(0, 0, 1920, 1080);
        var smallerDock = new PreviewRect(450, 960, 1000, 90);
        navigationAnchor.Place(anchorWork, smallerDock, 1, false, 500, 650, false, true);
        var reopenedOptions = navigationAnchor.Place(
            anchorWork,
            smallerDock,
            1,
            false,
            500,
            1400,
            false,
            false
        );
        Assert.True(
            reopenedOptions.X == 1195,
            "Reopening a closed panel uses its new opening anchor"
        );
    }

    [Fact]
    public void Moving_monitors_recalculates_placement_for_the_new_work_area()
    {
        var navigationAnchor = new PanelAnchor();
        navigationAnchor.Place(
            new(0, 0, 1920, 1080),
            new(450, 960, 1000, 90),
            1,
            false,
            500,
            1400,
            false,
            true
        );
        var movedMonitor = navigationAnchor.Place(
            new(-1920, 0, 1920, 1080),
            new(-1700, 960, 1200, 90),
            1,
            false,
            500,
            -750,
            true,
            false
        );
        Assert.True(
            movedMonitor.X < 0
                && movedMonitor.X >= -1908
                && movedMonitor.X + movedMonitor.Width <= -12,
            "Monitor changes reset panel placement within the new work area"
        );
    }

    [Fact]
    public void Changing_scale_recalculates_panel_width_and_position()
    {
        var navigationAnchor = new PanelAnchor();
        var anchorWork = new PreviewRect(0, 0, 1920, 1080);
        var smallerDock = new PreviewRect(450, 960, 1000, 90);
        navigationAnchor.Place(
            new(-1920, 0, 1920, 1080),
            new(-1700, 960, 1200, 90),
            1,
            false,
            500,
            -750,
            false,
            true
        );
        var changedScale = navigationAnchor.Place(
            anchorWork,
            smallerDock,
            1.5,
            false,
            500,
            1400,
            true,
            false
        );
        Assert.True(
            changedScale.Width == 615
                && changedScale.X >= 12
                && changedScale.X + changedScale.Width <= 1908,
            "DPI changes recalculate panel placement without retaining stale physical coordinates"
        );
    }

    [Fact]
    public void Top_docked_panels_fit_negative_monitor_coordinates()
    {
        var topWork = new PreviewRect(-1920, 0, 1920, 1080);
        var topDock = new PreviewRect(-1700, 12, 1400, 104);
        var topPanel = PanelLayout.Fit(topWork, topDock, 1.725, true, 900, -1900);
        Assert.True(
            topPanel.X >= topWork.X + 12
                && topPanel.Y >= topDock.Y + topDock.Height + 12
                && topPanel.X + topPanel.Width <= 0
                && topPanel.Y + topPanel.Height <= 1068,
            "Panel placement handles negative monitor coordinates, top docks and off-center anchors"
        );
    }

    [Fact]
    public void Panel_width_follows_the_selected_UI_size() =>
        Assert.True(
            PanelLayout.Width(1920, .85, false) < PanelLayout.Width(1920, 1, false)
                && PanelLayout.Width(1920, 1, false) < PanelLayout.Width(1920, 1.15, false),
            "Panel widths follow the selected small, normal and large UI sizes"
        );

    [Fact]
    public void Oversized_panels_do_not_cover_the_dock_on_small_screens()
    {
        var tinyPanel = PanelLayout.Fit(
            new(0, 0, 320, 240),
            new(20, 190, 280, 38),
            2.3,
            true,
            2000
        );
        Assert.True(
            tinyPanel.Width <= 296 && tinyPanel.Y >= 12 && tinyPanel.Y + tinyPanel.Height <= 178,
            "Oversized panel content is bounded on a small screen instead of covering the dock"
        );
    }

    [Fact]
    public void Normalizes_widget_layout()
    {
        var layoutSettings = new DockSettings
        {
            Apps = [new("a", "A", "a.exe"), new("b", "B", "b.exe"), new("c", "C", "c.exe")],
            AppGroups = [new("g", "Group", ["b"])],
            PinnedOrder = ["app:a", "group:g", "app:b", "app:c", "app:a", "missing"],
        };
        layoutSettings.Normalize();
        Assert.True(
            PinnedLayout
                .Visible(layoutSettings)
                .SequenceEqual(new[] { "app:a", "group:g", "app:c" }),
            "Unified pinned layout removes invalid references and hides grouped members without losing them"
        );
        Assert.True(
            PinnedLayout.Move(layoutSettings, "group:g", 1)
                && PinnedLayout
                    .Visible(layoutSettings)
                    .SequenceEqual(new[] { "app:a", "app:c", "group:g" })
                && layoutSettings.PinnedOrder.Contains("app:b"),
            "Groups move between shortcuts while retaining hidden member positions"
        );
        layoutSettings.AppGroups.Clear();
        Assert.True(
            PinnedLayout.Visible(layoutSettings).Contains("app:b")
                && !PinnedLayout.Move(layoutSettings, "missing", 1),
            "Dissolving a group restores every shortcut and invalid moves are ignored"
        );
    }

    [Fact]
    public void Preserves_preferred_monitor_through_failover()
    {
        var dualMonitors = new MonitorChoice[] { new("secondary", false), new("primary", true) };
        Assert.True(
            MonitorSelection.Resolve(dualMonitors, "SECONDARY") == "secondary",
            "Preferred monitor is selected by stable identity, independent of enumeration order"
        );
        string savedMonitor = "secondary";
        Assert.True(
            MonitorSelection.Resolve([new("primary", true)], savedMonitor) == "primary"
                && MonitorSelection.Resolve(dualMonitors, savedMonitor) == "secondary",
            "Disconnected monitor falls back temporarily and restores on reconnection"
        );
        Assert.True(
            MonitorSelection.Resolve(dualMonitors, null) == "primary"
                && MonitorSelection.Resolve([], savedMonitor) == null,
            "Default follows the primary display and empty topology is safe"
        );
        var monitorRoundtrip = JsonSerializer.Deserialize<DockSettings>(
            JsonSerializer.Serialize(new DockSettings { MonitorId = "monitor-interface-id" })
        )!;
        monitorRoundtrip.Normalize();
        Assert.True(
            monitorRoundtrip.MonitorId == "monitor-interface-id",
            "Monitor preference survives settings roundtrip and normalization"
        );
        Assert.True(
            RunningApps.Matches("explorer.exe", @"C:\Windows\EXPLORER.EXE"),
            "Bare executable matches case-insensitive process name"
        );
        Assert.True(
            RunningApps.Matches(@"C:\Apps\Tool.exe", "c:/apps/tool.exe")
                && !RunningApps.Matches(@"D:\Other\Tool.exe", @"C:\Apps\Tool.exe"),
            "Absolute executable identity does not conflate same-name programs"
        );
        Assert.True(
            !RunningApps.Matches("https://bing.com", @"C:\Chrome\chrome.exe")
                && !RunningApps.Matches(@"C:\Apps\Tool.lnk", @"C:\Apps\Tool.exe"),
            "URLs and shortcuts never guess the owning running app"
        );
    }

    [Fact]
    public void Reorders_widgets_without_losing_or_duplicating_entries()
    {
        var orderTest = new List<string> { "apps", "clock", "cpu", "notes" };
        Assert.True(
            WidgetOrder.MoveRelative(orderTest, "apps", "cpu", true)
                && orderTest.SequenceEqual(new[] { "clock", "cpu", "apps", "notes" }),
            "Dragging a widget forward inserts after target without offset error"
        );
        Assert.True(
            WidgetOrder.MoveRelative(orderTest, "notes", "clock", false)
                && orderTest.SequenceEqual(new[] { "notes", "clock", "cpu", "apps" }),
            "Dragging a widget backward inserts before target"
        );
        var orderBeforeInvalid = orderTest.ToArray();
        Assert.True(
            !WidgetOrder.Apply(orderTest, ["notes", "clock", "cpu", "cpu"])
                && !WidgetOrder.MoveRelative(orderTest, "foreign", "clock", true)
                && !WidgetOrder.MoveTo(orderTest, "notes", -1)
                && orderTest.SequenceEqual(orderBeforeInvalid),
            "Invalid or partial reorder never removes or duplicates widgets"
        );
        Assert.True(
            WidgetOrder.InsertAfter(orderTest, "timer", null)
                && orderTest[0] == "timer"
                && WidgetOrder.InsertAfter(orderTest, "battery", "clock")
                && orderTest.IndexOf("battery") == orderTest.IndexOf("clock") + 1
                && !WidgetOrder.InsertAfter(orderTest, "timer", "apps"),
            "New widgets can be inserted at start or chosen anchor without duplicates"
        );
        Assert.True(
            WidgetOrder.Apply(orderTest, orderTest.AsEnumerable().Reverse())
                && orderTest.SequenceEqual(
                    new[] { "apps", "cpu", "battery", "clock", "notes", "timer" }
                ),
            "Organizer applies complete permutation while preserving every widget"
        );
    }

    [Theory]
    [InlineData(true, false, false, false, false, false, false, false)]
    [InlineData(true, true, false, false, false, false, false, true)]
    [InlineData(true, false, true, false, false, false, false, true)]
    [InlineData(true, false, false, true, false, false, false, true)]
    [InlineData(true, false, false, false, true, true, false, true)]
    [InlineData(true, true, false, false, false, false, true, false)]
    [InlineData(false, false, false, false, false, false, false, true)]
    public void Dock_visibility_respects_interaction_and_fullscreen(
        bool autoHide,
        bool edge,
        bool overDock,
        bool panel,
        bool keepOnDesktop,
        bool desktop,
        bool fullscreen,
        bool expected
    )
    {
        var context = new DockVisibilityContext(
            true,
            true,
            false,
            false,
            false,
            false,
            false,
            false,
            false
        );
        Assert.Equal(
            expected,
            DockVisibilityPolicy.ShouldReveal(
                context with
                {
                    AutoHide = autoHide,
                    PointerAtEdge = edge,
                    PointerOverDock = overDock,
                    PanelOpen = panel,
                    KeepOnDesktop = keepOnDesktop,
                    DesktopActive = desktop,
                    Fullscreen = fullscreen,
                }
            )
        );
    }

    [Fact]
    public void Calendar_progress_respects_day_month_and_leap_year_boundaries()
    {
        Assert.True(
            Math.Abs(CalendarProgress.Year(new DateTime(2024, 7, 2)) - 50) < .001,
            "Year progress includes leap day"
        );
        Assert.True(
            CalendarProgress.Day(new DateTime(2026, 11, 15, 12, 0, 0)) == 50
                && CalendarProgress.Month(new DateTime(2026, 11, 1)) == 0,
            "Day and month boundaries"
        );
    }

    [Fact]
    public void Calendar_grid_starts_on_monday_and_includes_leap_day()
    {
        Assert.True(
            CalendarProgress.GridStart(new DateTime(2026, 11, 15)) == new DateTime(2026, 10, 26)
                && CalendarProgress.GridStart(new DateTime(2026, 11, 15)).AddDays(6)
                    == new DateTime(2026, 11, 1),
            "November 2026 starts in Sunday column of Monday-first calendar"
        );
        Assert.True(
            CalendarProgress.GridStart(new DateTime(2024, 2, 1)).DayOfWeek == DayOfWeek.Monday
                && Enumerable
                    .Range(0, 42)
                    .Select(i => CalendarProgress.GridStart(new DateTime(2024, 2, 1)).AddDays(i))
                    .Count(d => d.Month == 2) == 29,
            "Calendar grid includes every leap-February day"
        );
    }

    [Fact]
    public void Windows_preferences_keep_opt_in_reservation_and_accessibility_defaults()
    {
        var windowsPrefs = System.Text.Json.JsonSerializer.Deserialize<DockSettings>(
            "{\"ReserveSpace\":true,\"FollowSystemAccessibility\":false}"
        )!;
        Assert.True(
            windowsPrefs.ReserveSpace
                && !windowsPrefs.FollowSystemAccessibility
                && !new DockSettings().ReserveSpace
                && new DockSettings().FollowSystemAccessibility,
            "Windows preferences preserve opt-in space and system accessibility defaults"
        );
    }

    [Fact]
    public void Shortcut_drag_preserves_hidden_members_and_rejects_invalid_order()
    {
        var dragOrder = new DockSettings
        {
            Apps =
            [
                new("a", "A", "a.exe"),
                new("b", "B", "b.exe"),
                new("c", "C", "c.exe"),
                new("d", "D", "d.exe"),
            ],
            AppGroups = [new("g", "G", ["b"])],
            PinnedOrder = ["app:a", "app:b", "group:g", "app:c", "app:d"],
        };
        Assert.True(
            PinnedLayout.ApplyVisibleOrder(dragOrder, ["app:d", "app:a", "group:g", "app:c"])
                && PinnedLayout
                    .Visible(dragOrder)
                    .SequenceEqual(new[] { "app:d", "app:a", "group:g", "app:c" }),
            "Dropping the last shortcut at the start inserts it without swapping unrelated entries"
        );
        Assert.True(
            dragOrder.PinnedOrder[1] == "app:b"
                && dragOrder.AppGroups[0].AppIds.SequenceEqual(new[] { "b" })
                && dragOrder.Apps.Select(a => a.Id).SequenceEqual(new[] { "a", "b", "c", "d" }),
            "Reordering visible shortcuts preserves hidden member positions, group membership and application records"
        );
        var savedDragOrder = dragOrder.PinnedOrder.ToArray();
        Assert.True(
            !PinnedLayout.ApplyVisibleOrder(dragOrder, ["app:a"])
                && dragOrder.PinnedOrder.SequenceEqual(savedDragOrder),
            "A transient partial drag collection cannot remove saved shortcuts"
        );
        Assert.True(
            !PinnedLayout.ApplyVisibleOrder(dragOrder, ["app:d", "app:d", "group:g", "app:c"])
                && !PinnedLayout.ApplyVisibleOrder(
                    dragOrder,
                    ["app:d", "app:a", "group:g", "foreign"]
                )
                && dragOrder.PinnedOrder.SequenceEqual(savedDragOrder),
            "Duplicate and foreign drop identifiers are rejected without modifying order"
        );
        Assert.True(
            !PinnedLayout.ApplyVisibleOrder(dragOrder, savedDragOrder.Where(k => k != "app:b")),
            "Cancelled or unchanged drag does not write the settings"
        );
        Assert.True(
            PinnedLayout.ApplyVisibleOrder(dragOrder, ["app:a", "group:g", "app:c", "app:d"])
                && PinnedLayout
                    .Visible(dragOrder)
                    .SequenceEqual(new[] { "app:a", "group:g", "app:c", "app:d" }),
            "Dragging groups and shortcuts back restores the chosen visible order"
        );
    }

    [Fact]
    public void System_shortcuts_match_canonical_paths_but_not_unrelated_executables()
    {
        Assert.True(
            AppTargets.ShortcutKey("calc.exe", "C:\\Windows")
                == AppTargets.ShortcutKey(
                    "shell:AppsFolder\\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App",
                    "C:\\Windows"
                ),
            "Calculator quick access and installed application share one pin identity"
        );
        Assert.True(
            AppTargets.ShortcutKey("C:\\Windows\\System32\\calc.exe", "C:\\Windows")
                == AppTargets.ShortcutKey("calc.exe", "C:\\Windows"),
            "System Calculator path matches its quick access"
        );
        Assert.True(
            AppTargets.ShortcutKey("explorer.exe", "C:\\Windows")
                == AppTargets.ShortcutKey("C:\\Windows\\explorer.exe", "C:\\Windows"),
            "Explorer path and quick access share one pin identity"
        );
        Assert.True(
            AppTargets.ShortcutKey("D:\\Downloads\\calc.exe", "C:\\Windows")
                != AppTargets.ShortcutKey("calc.exe", "C:\\Windows")
                && AppTargets.ShortcutKey("D:\\Tools\\explorer.exe", "C:\\Windows")
                    != AppTargets.ShortcutKey("explorer.exe", "C:\\Windows"),
            "Unrelated executable names never impersonate system quick accesses"
        );
    }

    [Fact]
    public void Revealing_pinned_shortcuts_preserves_the_other_widgets()
    {
        var hiddenShortcuts = new DockSettings
        {
            Widgets = ["claude", "ram"],
            Apps = [new("saved", "Saved", "calc.exe")],
        };
        Assert.True(
            PinnedLayout.EnsureVisible(hiddenShortcuts)
                && hiddenShortcuts.Widgets.SequenceEqual(new[] { "apps", "claude", "ram" }),
            "Pinning can reveal the existing applications section without reordering other widgets"
        );
        Assert.True(
            !PinnedLayout.EnsureVisible(hiddenShortcuts)
                && hiddenShortcuts.Widgets.Count(w => w == "apps") == 1
                && hiddenShortcuts.Apps.Count == 1,
            "Revealing shortcuts is idempotent and preserves saved shortcuts"
        );
        hiddenShortcuts.Widgets = ["claude", "apps", "ram"];
        Assert.True(
            !PinnedLayout.EnsureVisible(hiddenShortcuts) && hiddenShortcuts.Widgets[1] == "apps",
            "Already visible shortcuts keep their chosen widget position"
        );
    }

    [Fact]
    public void Options_have_cycle_free_navigation_to_preferences()
    {
        foreach (
            string page in new[]
            {
                "appearance",
                "layout-preferences",
                "widget-preferences",
                "apps-manager",
                "windows-settings",
                "installation",
                "backups",
                "accessibility",
                "dock-settings",
                "installed-apps",
                "shortcut-editor",
                "group-editor",
                "app-group",
                "app-windows",
                "recent-documents",
                "folder-stack-12",
                "health",
                "update-preview",
                "restore-version",
                "backup-preview",
                "backup-recovery",
                "gallery",
                "order",
            }
        )
        {
            string? current = page;
            var visited = new HashSet<string>();
            while (current != null && visited.Add(current))
                current = PanelNavigation.Parent(current);
            Assert.True(
                current == null && visited.Contains("settings"),
                "Options have a cycle-free return to preferences: " + page
            );
        }
    }

    [Fact]
    public void Roots_and_editors_have_the_expected_back_destinations()
    {
        Assert.True(
            PanelNavigation.Parent("settings") == null && PanelNavigation.Parent("claude") == null,
            "Root pages do not create misleading back destinations"
        );
        Assert.True(
            PanelNavigation.Parent("task-editor") == "tasks"
                && PanelNavigation.Parent("calendar-exceptions") == "calendar"
                && PanelNavigation.Parent("claude-direct-consent") == "claude",
            "Editors and setup return to their relevant widget"
        );
    }

    [Theory]
    [InlineData(19, 0, 20, 0)]
    [InlineData(0, 20, 20, 19)]
    [InlineData(7, 7, 20, 7)]
    [InlineData(7, 8, 20, 7)]
    [InlineData(-1, 0, 20, -1)]
    [InlineData(0, 0, 0, -1)]
    [InlineData(0, 21, 20, -1)]
    public void Shortcut_drag_destination_respects_list_bounds(
        int source,
        int insertion,
        int count,
        int expected
    ) => Assert.Equal(expected, ShortcutDragLayout.Destination(source, insertion, count));

    [Fact]
    public void Shortcut_drag_scroll_is_bounded_and_only_runs_at_viewport_edges()
    {
        Assert.True(
            ShortcutDragLayout.ScrollStep(-1, 295, 360, 300) == 0
                && ShortcutDragLayout.ScrollStep(100, 301, 360, 300) == 0,
            "Dragging outside a list stops its automatic scrolling"
        );
        Assert.True(
            ShortcutDragLayout.ScrollStep(100, 150, 360, 300) == 0
                && ShortcutDragLayout.ScrollStep(100, 0, 360, 300) == -14
                && ShortcutDragLayout.ScrollStep(100, 300, 360, 300) == 14,
            "Scrolling only runs at viewport edges and has a bounded speed"
        );
        Assert.True(
            ShortcutDragLayout.ScrollStep(100, 290, 360, 300)
                > ShortcutDragLayout.ScrollStep(100, 275, 360, 300)
                && ShortcutDragLayout.ScrollStep(0, double.NaN, 360, 300) == 0,
            "Edge scrolling accelerates gradually and rejects invalid coordinates"
        );
    }
}
