using Xunit;

namespace Brisa.Tests;

public sealed class DockTests
{
    [Fact]
    public Task Wide_and_narrow_widgets_can_reach_either_end_using_their_unclipped_drag_center() =>
        CoreFixture.Verify(
            "Wide and narrow widgets can reach either end using their unclipped drag center",
            0
        );

    [Fact]
    public Task Drag_destination_handles_negative_origins_and_invalid_pointer_readings() =>
        CoreFixture.Verify(
            "Drag destination handles negative origins and invalid pointer readings",
            0
        );

    [Fact]
    public Task Edge_scrolling_has_a_stable_speed_across_frame_rates() =>
        CoreFixture.Verify("Edge scrolling has a stable speed across frame rates", 0);

    [Fact]
    public Task Edge_scrolling_stops_at_either_boundary_and_stays_still_away_from_the_edges() =>
        CoreFixture.Verify(
            "Edge scrolling stops at either boundary and stays still away from the edges",
            0
        );

    [Fact]
    public Task Persisted_Edge_token_bottom_survives_JSON_round_trip_byte_for_byte() =>
        CoreFixture.Verify("Persisted Edge token bottom survives JSON round trip byte for byte", 0);

    [Fact]
    public Task Persisted_Edge_token_top_survives_JSON_round_trip_byte_for_byte() =>
        CoreFixture.Verify("Persisted Edge token top survives JSON round trip byte for byte", 0);

    [Fact]
    public Task Options_keep_their_horizontal_position_after_dock_resize_and_back_navigation() =>
        CoreFixture.Verify(
            "Options keep their horizontal position after dock resize and back navigation",
            0
        );

    [Fact]
    public Task Regression_scenario_would_move_the_panel_when_using_the_rebuilt_dock_anchor() =>
        CoreFixture.Verify(
            "Regression scenario would move the panel when using the rebuilt dock anchor",
            0
        );

    [Fact]
    public Task Wide_panels_fit_the_monitor_and_return_to_the_original_narrow_position() =>
        CoreFixture.Verify(
            "Wide panels fit the monitor and return to the original narrow position",
            0
        );

    [Fact]
    public Task Clicking_a_different_dock_element_starts_a_fresh_panel_anchor() =>
        CoreFixture.Verify("Clicking a different dock element starts a fresh panel anchor", 0);

    [Fact]
    public Task Reopening_a_closed_panel_uses_its_new_opening_anchor() =>
        CoreFixture.Verify("Reopening a closed panel uses its new opening anchor", 0);

    [Fact]
    public Task Monitor_changes_reset_panel_placement_within_the_new_work_area() =>
        CoreFixture.Verify("Monitor changes reset panel placement within the new work area", 0);

    [Fact]
    public Task DPI_changes_recalculate_panel_placement_without_retaining_stale_physical_coordinates() =>
        CoreFixture.Verify(
            "DPI changes recalculate panel placement without retaining stale physical coordinates",
            0
        );

    [Fact]
    public Task Panels_fit_above_a_bottom_dock_on_a_short_secondary_monitor_at_all_three_sizes_and_DPI_scales() =>
        CoreFixture.Verify(
            "Panels fit above a bottom dock on a short secondary monitor at all three sizes and DPI scales",
            0
        );

    [Fact]
    public Task Panel_placement_handles_negative_monitor_coordinates_top_docks_and_off_center_anchors() =>
        CoreFixture.Verify(
            "Panel placement handles negative monitor coordinates, top docks and off-center anchors",
            0
        );

    [Fact]
    public Task Panel_widths_follow_the_selected_small_normal_and_large_UI_sizes() =>
        CoreFixture.Verify("Panel widths follow the selected small, normal and large UI sizes", 0);

    [Fact]
    public Task Oversized_panel_content_is_bounded_on_a_small_screen_instead_of_covering_the_dock() =>
        CoreFixture.Verify(
            "Oversized panel content is bounded on a small screen instead of covering the dock",
            0
        );

    [Fact]
    public Task Reset_display_rounds_the_minute_boundary_without_delaying_actual_expiry() =>
        CoreFixture.Verify(
            "Reset display rounds the minute boundary without delaying actual expiry",
            0
        );

    [Fact]
    public Task Preferred_monitor_is_selected_by_stable_identity_independent_of_enumeration_order() =>
        CoreFixture.Verify(
            "Preferred monitor is selected by stable identity, independent of enumeration order",
            0
        );

    [Fact]
    public Task Disconnected_monitor_falls_back_temporarily_and_restores_on_reconnection() =>
        CoreFixture.Verify(
            "Disconnected monitor falls back temporarily and restores on reconnection",
            0
        );

    [Fact]
    public Task Default_follows_the_primary_display_and_empty_topology_is_safe() =>
        CoreFixture.Verify("Default follows the primary display and empty topology is safe", 0);

    [Fact]
    public Task Dragging_a_widget_forward_inserts_after_target_without_offset_error() =>
        CoreFixture.Verify(
            "Dragging a widget forward inserts after target without offset error",
            0
        );

    [Fact]
    public Task Dragging_a_widget_backward_inserts_before_target() =>
        CoreFixture.Verify("Dragging a widget backward inserts before target", 0);

    [Fact]
    public Task Invalid_or_partial_reorder_never_removes_or_duplicates_widgets() =>
        CoreFixture.Verify("Invalid or partial reorder never removes or duplicates widgets", 0);

    [Fact]
    public Task New_widgets_can_be_inserted_at_start_or_chosen_anchor_without_duplicates() =>
        CoreFixture.Verify(
            "New widgets can be inserted at start or chosen anchor without duplicates",
            0
        );

    [Fact]
    public Task Organizer_applies_complete_permutation_while_preserving_every_widget() =>
        CoreFixture.Verify(
            "Organizer applies complete permutation while preserving every widget",
            0
        );

    [Fact]
    public Task Auto_hide_hides_an_unattended_dock() =>
        CoreFixture.Verify("Auto-hide hides an unattended dock", 0);

    [Fact]
    public Task Screen_edge_reveals_dock() => CoreFixture.Verify("Screen edge reveals dock", 0);

    [Fact]
    public Task Pointer_over_dock_preserves_interaction() =>
        CoreFixture.Verify("Pointer over dock preserves interaction", 0);

    [Fact]
    public Task Open_panel_holds_dock_visible() =>
        CoreFixture.Verify("Open panel holds dock visible", 0);

    [Fact]
    public Task Fullscreen_guard_overrides_edge_reveal() =>
        CoreFixture.Verify("Fullscreen guard overrides edge reveal", 0);

    [Fact]
    public Task Disabling_auto_hide_always_reveals_dock() =>
        CoreFixture.Verify("Disabling auto-hide always reveals dock", 0);

    [Fact]
    public Task Docker_layout_allows_another_installation_drive() =>
        CoreFixture.Verify("Docker layout allows another installation drive", 0);

    [Fact]
    public Task Reserved_strip_includes_both_gaps_and_stays_bounded_on_a_short_monitor() =>
        CoreFixture.Verify(
            "Reserved strip includes both gaps and stays bounded on a short monitor",
            0
        );

    [Fact]
    public Task Top_reservation_does_not_progressively_shrink_the_dock_work_area() =>
        CoreFixture.Verify("Top reservation does not progressively shrink the dock work area", 0);

    [Fact]
    public Task Bottom_reservation_handles_monitors_with_negative_origins() =>
        CoreFixture.Verify("Bottom reservation handles monitors with negative origins", 0);

    [Fact]
    public Task Reservation_cannot_expand_a_different_monitor_work_area() =>
        CoreFixture.Verify("Reservation cannot expand a different monitor work area", 0);

    [Fact]
    public Task Pinning_can_reveal_the_existing_applications_section_without_reordering_other_widgets() =>
        CoreFixture.Verify(
            "Pinning can reveal the existing applications section without reordering other widgets",
            0
        );

    [Fact]
    public Task Editors_and_setup_return_to_their_relevant_widget() =>
        CoreFixture.Verify("Editors and setup return to their relevant widget", 0);

    [Fact]
    public Task Dragging_outside_a_list_stops_its_automatic_scrolling() =>
        CoreFixture.Verify("Dragging outside a list stops its automatic scrolling", 0);

    [Fact]
    public Task Scrolling_only_runs_at_viewport_edges_and_has_a_bounded_speed() =>
        CoreFixture.Verify("Scrolling only runs at viewport edges and has a bounded speed", 0);

    [Fact]
    public Task Edge_scrolling_accelerates_gradually_and_rejects_invalid_coordinates() =>
        CoreFixture.Verify(
            "Edge scrolling accelerates gradually and rejects invalid coordinates",
            0
        );

    [Fact]
    public Task Tray_menu_opens_above_its_icon_on_the_icon_monitor() =>
        CoreFixture.Verify("Tray menu opens above its icon on the icon monitor", 0);

    [Fact]
    public Task Tray_menu_stays_inside_small_work_areas_instead_of_following_the_dock() =>
        CoreFixture.Verify(
            "Tray menu stays inside small work areas instead of following the dock",
            0
        );

    [Fact]
    public Task Tray_menu_clamps_at_the_left_screen_edge() =>
        CoreFixture.Verify("Tray menu clamps at the left screen edge", 0);

    [Fact]
    public Task Tray_menu_falls_back_to_a_valid_scale_for_invalid_DPI_input() =>
        CoreFixture.Verify("Tray menu falls back to a valid scale for invalid DPI input", 0);
}
