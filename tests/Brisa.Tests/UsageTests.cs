using Xunit;

namespace Brisa.Tests;

public sealed class UsageTests
{
    [Fact]
    public Task Persisted_ClaudeSource_token_code_survives_JSON_round_trip_byte_for_byte() =>
        CoreFixture.Verify(
            "Persisted ClaudeSource token code survives JSON round trip byte for byte",
            0
        );

    [Fact]
    public Task Persisted_ClaudeSource_token_desktop_survives_JSON_round_trip_byte_for_byte() =>
        CoreFixture.Verify(
            "Persisted ClaudeSource token desktop survives JSON round trip byte for byte",
            0
        );

    [Fact]
    public Task Persisted_ClaudeSource_token_off_survives_JSON_round_trip_byte_for_byte() =>
        CoreFixture.Verify(
            "Persisted ClaudeSource token off survives JSON round trip byte for byte",
            0
        );

    [Fact]
    public Task Typing_the_quota_window_Sesi_n_keeps_its_legacy_alert_key() =>
        CoreFixture.Verify("Typing the quota window Sesión keeps its legacy alert key", 0);

    [Fact]
    public Task Typing_the_quota_window_Semana_keeps_its_legacy_alert_key() =>
        CoreFixture.Verify("Typing the quota window Semana keeps its legacy alert key", 0);

    [Fact]
    public Task Typing_the_quota_window_Fable_keeps_its_legacy_alert_key() =>
        CoreFixture.Verify("Typing the quota window Fable keeps its legacy alert key", 0);

    [Fact]
    public Task Claude_and_Codex_have_independent_initial_polling_budgets() =>
        CoreFixture.Verify("Claude and Codex have independent initial polling budgets", 0);

    [Fact]
    public Task In_flight_quota_refresh_cannot_queue_a_duplicate_even_after_its_interval() =>
        CoreFixture.Verify(
            "In-flight quota refresh cannot queue a duplicate even after its interval",
            0
        );

    [Fact]
    public Task One_second_ticks_and_early_automatic_refreshes_do_not_trigger_quota_queries() =>
        CoreFixture.Verify(
            "One-second ticks and early automatic refreshes do not trigger quota queries",
            0
        );

    [Fact]
    public Task Manual_Codex_refresh_becomes_available_after_thirty_seconds_without_refreshing_Claude() =>
        CoreFixture.Verify(
            "Manual Codex refresh becomes available after thirty seconds without refreshing Claude",
            0
        );

    [Fact]
    public Task Automatic_quota_refresh_becomes_due_at_its_five_minute_boundary() =>
        CoreFixture.Verify("Automatic quota refresh becomes due at its five-minute boundary", 0);

    [Fact]
    public Task Direct_Desktop_parser_preserves_session_week_and_Fable_quotas_with_reset_dates_even_when_model_ID_is_null() =>
        CoreFixture.Verify(
            "Direct Desktop parser preserves session, week and Fable quotas with reset dates even when model ID is null",
            0
        );

    [Fact]
    public Task Direct_parser_rejects_malformed_and_invalid_percentages_without_inventing_missing_Fable_usage() =>
        CoreFixture.Verify(
            "Direct parser rejects malformed and invalid percentages without inventing missing Fable usage",
            0
        );

    [Fact]
    public Task Direct_quota_connection_sends_only_authenticated_GET_to_its_fixed_destination_and_caches_repeated_refreshes() =>
        CoreFixture.Verify(
            "Direct quota connection sends only authenticated GET to its fixed destination and caches repeated refreshes",
            0
        );

    [Fact]
    public Task Desktop_usage_rate_limiting_enforces_at_least_fifteen_minutes_of_backoff() =>
        CoreFixture.Verify(
            "Desktop usage rate limiting enforces at least fifteen minutes of backoff",
            0
        );

    [Fact]
    public Task Expired_Desktop_authorization_shows_no_cached_quotas_as_current() =>
        CoreFixture.Verify("Expired Desktop authorization shows no cached quotas as current", 0);

    [Fact]
    public Task Desktop_quota_reads_real_zero_and_weekly_percentages_without_inventing_reset_dates() =>
        CoreFixture.Verify(
            "Desktop quota reads real zero and weekly percentages without inventing reset dates",
            0
        );

    [Fact]
    public Task Old_Desktop_quota_remains_visibly_stale_instead_of_becoming_a_fresh_reading() =>
        CoreFixture.Verify(
            "Old Desktop quota remains visibly stale instead of becoming a fresh reading",
            0
        );

    [Fact]
    public Task Claude_source_selection_survives_settings_roundtrip() =>
        CoreFixture.Verify("Claude source selection survives settings roundtrip", 0);

    [Fact]
    public Task Unknown_Claude_sources_fall_back_to_the_existing_Code_connector() =>
        CoreFixture.Verify("Unknown Claude sources fall back to the existing Code connector", 0);

    [Fact]
    public Task Restoring_a_backup_cannot_silently_enable_the_Desktop_quota_reader() =>
        CoreFixture.Verify("Restoring a backup cannot silently enable the Desktop quota reader", 0);

    [Fact]
    public Task Quota_graphs_separate_samples_from_different_Claude_sources() =>
        CoreFixture.Verify("Quota graphs separate samples from different Claude sources", 0);

    [Fact]
    public Task Quota_trend_orders_real_readings_and_splits_at_reset_changes_without_mixing_providers_or_invalid_values() =>
        CoreFixture.Verify(
            "Quota trend orders real readings and splits at reset changes without mixing providers or invalid values",
            0
        );

    [Fact]
    public Task Empty_and_single_reading_quota_trends_preserve_missing_data_without_manufacturing_a_curve() =>
        CoreFixture.Verify(
            "Empty and single-reading quota trends preserve missing data without manufacturing a curve",
            0
        );

    [Fact]
    public Task Quota_chart_bounds_retained_points_while_preserving_chronological_order() =>
        CoreFixture.Verify(
            "Quota chart bounds retained points while preserving chronological order",
            0
        );

    [Fact]
    public Task Quota_history_avoids_duplicate_unchanged_readings() =>
        CoreFixture.Verify("Quota history avoids duplicate unchanged readings", 0);

    [Fact]
    public Task Quota_history_never_records_disconnected_or_stale_readings_as_fresh() =>
        CoreFixture.Verify(
            "Quota history never records disconnected or stale readings as fresh",
            0
        );

    [Fact]
    public Task Quota_alert_identity_changes_at_a_new_reset_window() =>
        CoreFixture.Verify("Quota alert identity changes at a new reset window", 0);

    [Fact]
    public Task Codex_windows_and_percentages() =>
        CoreFixture.Verify("Codex windows and percentages", 0);

    [Fact]
    public Task Expired_quota_is_stale_never_reset_to_zero() =>
        CoreFixture.Verify("Expired quota is stale, never reset to zero", 0);

    [Fact]
    public Task Prefer_Codex_named_bucket_over_legacy_view() =>
        CoreFixture.Verify("Prefer Codex named bucket over legacy view", 0);

    [Fact]
    public Task Null_quota_is_unavailable() => CoreFixture.Verify("Null quota is unavailable", 0);

    [Fact]
    public Task Claude_official_statusLine_fields() =>
        CoreFixture.Verify("Claude official statusLine fields", 0);

    [Fact]
    public Task Independent_Claude_windows_and_unknown_reset() =>
        CoreFixture.Verify("Independent Claude windows and unknown reset", 0);

    [Fact]
    public Task Missing_data_is_unavailable_not_zero_usage() =>
        CoreFixture.Verify("Missing data is unavailable, not zero usage", 0);

    [Fact]
    public Task Missing_Claude_bridge_file_stays_disconnected() =>
        CoreFixture.Verify("Missing Claude bridge file stays disconnected", 0);

    [Fact]
    public Task Missing_Desktop_history_is_handled_without_reading_any_other_session_files() =>
        CoreFixture.Verify(
            "Missing Desktop history is handled without reading any other session files",
            0
        );

    [Fact]
    public Task A_partial_Desktop_history_write_returns_a_recoverable_read_error() =>
        CoreFixture.Verify("A partial Desktop history write returns a recoverable read error", 0);

    [Fact]
    public Task Codex_stdio_initialize_initialized_account_read_protocol_against_isolated_fake_process() =>
        CoreFixture.Verify(
            "Codex stdio initialize/initialized/account read protocol against isolated fake process",
            0
        );

    [Fact]
    public Task Codex_initialize_sends_the_Brisa_assembly_version_to_the_isolated_process() =>
        CoreFixture.Verify(
            "Codex initialize sends the Brisa assembly version to the isolated process",
            0
        );

    [Fact]
    public Task Retained_failure_readings_cannot_become_fresh_history_samples_or_quota_alerts() =>
        CoreFixture.Verify(
            "Retained failure readings cannot become fresh history samples or quota alerts",
            0
        );

    [Fact]
    public Task Expired_authorization_clears_previously_retained_quotas() =>
        CoreFixture.Verify("Expired authorization clears previously retained quotas", 0);

    [Fact]
    public Task Quota_cancellation_propagates_without_starting_a_request_or_replacing_the_last_snapshot() =>
        CoreFixture.Verify(
            "Quota cancellation propagates without starting a request or replacing the last snapshot",
            0
        );

    [Fact]
    public Task Codex_protocol_failure_is_bounded_clears_unavailable_quotas_and_uses_a_local_message_error() =>
        CoreFixture.Verify(
            "Codex protocol failure is bounded, clears unavailable quotas and uses a local message: error",
            0
        );

    [Fact]
    public Task Codex_protocol_failure_is_bounded_clears_unavailable_quotas_and_uses_a_local_message_malformed() =>
        CoreFixture.Verify(
            "Codex protocol failure is bounded, clears unavailable quotas and uses a local message: malformed",
            0
        );

    [Fact]
    public Task Codex_protocol_failure_is_bounded_clears_unavailable_quotas_and_uses_a_local_message_exit() =>
        CoreFixture.Verify(
            "Codex protocol failure is bounded, clears unavailable quotas and uses a local message: exit",
            0
        );

    [Fact]
    public Task Public_API_rate_limits_produce_a_retry_later_message_instead_of_an_authentication_flow() =>
        CoreFixture.Verify(
            "Public API rate limits produce a retry-later message instead of an authentication flow",
            0
        );
}
