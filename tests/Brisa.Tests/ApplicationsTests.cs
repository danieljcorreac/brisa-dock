using Xunit;

namespace Brisa.Tests;

public sealed class ApplicationsTests
{
    [Fact]
    public Task Unified_pinned_layout_removes_invalid_references_and_hides_grouped_members_without_losing_them() =>
        CoreFixture.Verify(
            "Unified pinned layout removes invalid references and hides grouped members without losing them",
            0
        );

    [Fact]
    public Task Groups_move_between_shortcuts_while_retaining_hidden_member_positions() =>
        CoreFixture.Verify(
            "Groups move between shortcuts while retaining hidden member positions",
            0
        );

    [Fact]
    public Task Dissolving_a_group_restores_every_shortcut_and_invalid_moves_are_ignored() =>
        CoreFixture.Verify(
            "Dissolving a group restores every shortcut and invalid moves are ignored",
            0
        );

    [Fact]
    public Task Bare_executable_matches_case_insensitive_process_name() =>
        CoreFixture.Verify("Bare executable matches case-insensitive process name", 0);

    [Fact]
    public Task Absolute_executable_identity_does_not_conflate_same_name_programs() =>
        CoreFixture.Verify("Absolute executable identity does not conflate same-name programs", 0);

    [Fact]
    public Task URLs_and_shortcuts_never_guess_the_owning_running_app() =>
        CoreFixture.Verify("URLs and shortcuts never guess the owning running app", 0);

    [Fact]
    public Task Running_windows_grouped_by_executable_with_stable_ordering_and_duplicate_filtering() =>
        CoreFixture.Verify(
            "Running windows grouped by executable with stable ordering and duplicate filtering",
            0
        );

    [Fact]
    public Task Groups_normalize_duplicate_identities_missing_shortcuts_and_exclusive_membership() =>
        CoreFixture.Verify(
            "Groups normalize duplicate identities, missing shortcuts and exclusive membership",
            0
        );

    [Fact]
    public Task Moving_a_shortcut_transfers_membership_without_losing_pinned_app() =>
        CoreFixture.Verify("Moving a shortcut transfers membership without losing pinned app", 0);

    [Fact]
    public Task Unpinning_removes_group_references_without_affecting_other_shortcuts() =>
        CoreFixture.Verify(
            "Unpinning removes group references without affecting other shortcuts",
            0
        );

    [Fact]
    public Task Dissolving_groups_preserves_all_pinned_shortcuts() =>
        CoreFixture.Verify("Dissolving groups preserves all pinned shortcuts", 0);

    [Fact]
    public Task Startup_executable_path_is_quoted_without_shell_expansion() =>
        CoreFixture.Verify("Startup executable path is quoted without shell expansion", 0);

    [Fact]
    public Task Existing_application_shortcuts_remain_applications_when_the_folder_field_is_absent() =>
        CoreFixture.Verify(
            "Existing application shortcuts remain applications when the folder field is absent",
            0
        );

    [Fact]
    public Task Steam_shortcut_aliases_share_game_identity() =>
        CoreFixture.Verify("Steam shortcut aliases share game identity", 0);

    [Fact]
    public Task Steam_game_identity_rejects_invalid_IDs_and_additional_commands() =>
        CoreFixture.Verify("Steam game identity rejects invalid IDs and additional commands", 0);

    [Fact]
    public Task Steam_helpers_group_together_without_merging_games() =>
        CoreFixture.Verify("Steam helpers group together without merging games", 0);

    [Fact]
    public Task Steam_installed_game_manifest() =>
        CoreFixture.Verify("Steam installed game manifest", 0);

    [Fact]
    public Task Steam_manifest_cannot_escape_install_directory() =>
        CoreFixture.Verify("Steam manifest cannot escape install directory", 0);

    [Fact]
    public Task Modern_and_legacy_Steam_library_paths() =>
        CoreFixture.Verify("Modern and legacy Steam library paths", 0);

    [Fact]
    public Task Docker_frontend_layout_resolves_to_launcher_candidate() =>
        CoreFixture.Verify("Docker frontend layout resolves to launcher candidate", 0);

    [Fact]
    public Task Unrelated_frontends_are_not_Docker_launchers() =>
        CoreFixture.Verify("Unrelated frontends are not Docker launchers", 0);

    [Fact]
    public Task Docker_pinned_launcher_matches_real_frontend_without_changing_its_executable() =>
        CoreFixture.Verify(
            "Docker pinned launcher matches real frontend without changing its executable",
            0
        );

    [Fact]
    public Task Same_filename_in_another_directory_is_not_a_launcher_match() =>
        CoreFixture.Verify("Same filename in another directory is not a launcher match", 0);

    [Fact]
    public Task Generic_browser_shortcut_includes_all_matching_profiles() =>
        CoreFixture.Verify("Generic browser shortcut includes all matching profiles", 0);

    [Fact]
    public Task Specific_browser_shortcut_preserves_its_own_profile() =>
        CoreFixture.Verify("Specific browser shortcut preserves its own profile", 0);

    [Fact]
    public Task Launcher_grouping_preserves_executable_for_HWND_validation() =>
        CoreFixture.Verify("Launcher grouping preserves executable for HWND validation", 0);

    [Fact]
    public Task Updater_shortcut_selects_its_application_rather_than_Update_exe() =>
        CoreFixture.Verify("Updater shortcut selects its application rather than Update.exe", 0);

    [Fact]
    public Task Updater_accepts_equals_argument_form() =>
        CoreFixture.Verify("Updater accepts equals argument form", 0);

    [Fact]
    public Task Unrelated_launchers_are_not_treated_as_updaters() =>
        CoreFixture.Verify("Unrelated launchers are not treated as updaters", 0);

    [Fact]
    public Task Updating_an_application_keeps_both_versions_under_its_original_shortcut() =>
        CoreFixture.Verify(
            "Updating an application keeps both versions under its original shortcut",
            0
        );

    [Fact]
    public Task Updater_matching_preserves_the_real_process_executable_for_window_validation() =>
        CoreFixture.Verify(
            "Updater matching preserves the real process executable for window validation",
            0
        );

    [Fact]
    public Task Dropping_the_last_shortcut_at_the_start_inserts_it_without_swapping_unrelated_entries() =>
        CoreFixture.Verify(
            "Dropping the last shortcut at the start inserts it without swapping unrelated entries",
            0
        );

    [Fact]
    public Task Reordering_visible_shortcuts_preserves_hidden_member_positions_group_membership_and_application_records() =>
        CoreFixture.Verify(
            "Reordering visible shortcuts preserves hidden member positions, group membership and application records",
            0
        );

    [Fact]
    public Task A_transient_partial_drag_collection_cannot_remove_saved_shortcuts() =>
        CoreFixture.Verify("A transient partial drag collection cannot remove saved shortcuts", 0);

    [Fact]
    public Task Dragging_groups_and_shortcuts_back_restores_the_chosen_visible_order() =>
        CoreFixture.Verify(
            "Dragging groups and shortcuts back restores the chosen visible order",
            0
        );

    [Fact]
    public Task Unrelated_executable_names_never_impersonate_system_quick_accesses() =>
        CoreFixture.Verify("Unrelated executable names never impersonate system quick accesses", 0);

    [Fact]
    public Task Revealing_shortcuts_is_idempotent_and_preserves_saved_shortcuts() =>
        CoreFixture.Verify("Revealing shortcuts is idempotent and preserves saved shortcuts", 0);

    [Fact]
    public Task Already_visible_shortcuts_keep_their_chosen_widget_position() =>
        CoreFixture.Verify("Already visible shortcuts keep their chosen widget position", 0);
}
