using Xunit;

namespace Brisa.Tests;

public sealed class DeploymentTests
{
    [Fact]
    public Task Completed_background_sources_release_their_slot() =>
        CoreFixture.Verify("Completed background sources release their slot", 0);

    [Fact]
    public Task Cancellation_releases_a_pending_source_without_reporting_a_shutdown_error() =>
        CoreFixture.Verify(
            "Cancellation releases a pending source without reporting a shutdown error",
            0
        );

    [Fact]
    public Task Task_archives_survive_portable_backup_roundtrip_with_completion_state_intact() =>
        CoreFixture.Verify(
            "Task archives survive portable backup roundtrip with completion state intact",
            0
        );

    [Fact]
    public Task Existing_task_data_remains_active_when_the_archive_field_is_absent() =>
        CoreFixture.Verify("Existing task data remains active when the archive field is absent", 0);

    [Fact]
    public Task Desktop_AES_GCM_cache_decrypts_only_an_authenticated_payload_and_retains_readable_JSON_after_buffer_cleanup() =>
        CoreFixture.Verify(
            "Desktop AES-GCM cache decrypts only an authenticated payload and retains readable JSON after buffer cleanup",
            0
        );

    [Fact]
    public Task Repeated_calendar_imports_update_by_UID_while_preserving_archive_and_reminder_preferences() =>
        CoreFixture.Verify(
            "Repeated calendar imports update by UID while preserving archive and reminder preferences",
            0
        );

    [Fact]
    public Task Calendar_archive_and_normalization_preserve_valid_unique_events() =>
        CoreFixture.Verify("Calendar archive and normalization preserve valid unique events", 0);

    [Fact]
    public Task Archived_notes_retain_content_and_do_not_recreate_legacy_copies() =>
        CoreFixture.Verify("Archived notes retain content and do not recreate legacy copies", 0);

    [Fact]
    public Task Packaged_application_target_preserves_AUMID() =>
        CoreFixture.Verify("Packaged application target preserves AUMID", 0);

    [Fact]
    public Task Distinct_packaged_identities_do_not_merge_under_one_host() =>
        CoreFixture.Verify("Distinct packaged identities do not merge under one host", 0);

    [Fact]
    public Task Unrelated_packaged_app_does_not_match() =>
        CoreFixture.Verify("Unrelated packaged app does not match", 0);

    [Fact]
    public Task Reservation_is_opt_in_and_releases_its_space_for_auto_hide() =>
        CoreFixture.Verify("Reservation is opt-in and releases its space for auto-hide", 0);

    [Fact]
    public Task Distribution_accepts_a_complete_manifest_and_matching_payload() =>
        CoreFixture.Verify("Distribution accepts a complete manifest and matching payload", 0);

    [Fact]
    public Task Distribution_rejects_unsafe_private_or_unlisted_payload_escape_txt() =>
        CoreFixture.Verify(
            "Distribution rejects unsafe, private or unlisted payload: ../escape.txt",
            0
        );

    [Fact]
    public Task Distribution_rejects_unsafe_private_or_unlisted_payload_absolute_txt() =>
        CoreFixture.Verify(
            "Distribution rejects unsafe, private or unlisted payload: /absolute.txt",
            0
        );

    [Fact]
    public Task Distribution_rejects_unsafe_private_or_unlisted_payload_C_outside_txt() =>
        CoreFixture.Verify(
            "Distribution rejects unsafe, private or unlisted payload: C:/outside.txt",
            0
        );

    [Fact]
    public Task Distribution_rejects_unsafe_private_or_unlisted_payload_folder_escape_txt() =>
        CoreFixture.Verify(
            "Distribution rejects unsafe, private or unlisted payload: folder/../escape.txt",
            0
        );

    [Fact]
    public Task Distribution_rejects_unsafe_private_or_unlisted_payload_folder_CON_txt() =>
        CoreFixture.Verify(
            "Distribution rejects unsafe, private or unlisted payload: folder/CON.txt",
            0
        );

    [Fact]
    public Task Distribution_rejects_unsafe_private_or_unlisted_payload_folder_trailing() =>
        CoreFixture.Verify(
            "Distribution rejects unsafe, private or unlisted payload: folder/trailing. ",
            0
        );

    [Fact]
    public Task Distribution_rejects_unsafe_private_or_unlisted_payload_data_dock_json() =>
        CoreFixture.Verify(
            "Distribution rejects unsafe, private or unlisted payload: data/dock.json",
            0
        );

    [Fact]
    public Task Distribution_rejects_unsafe_private_or_unlisted_payload_qa_data_dock_json() =>
        CoreFixture.Verify(
            "Distribution rejects unsafe, private or unlisted payload: qa-data/dock.json",
            0
        );

    [Fact]
    public Task Distribution_rejects_unsafe_private_or_unlisted_payload_private_key() =>
        CoreFixture.Verify(
            "Distribution rejects unsafe, private or unlisted payload: private.key",
            0
        );

    [Fact]
    public Task Distribution_rejects_unsafe_private_or_unlisted_payload_private_pem() =>
        CoreFixture.Verify(
            "Distribution rejects unsafe, private or unlisted payload: private.pem",
            0
        );

    [Fact]
    public Task Distribution_rejects_unsafe_private_or_unlisted_payload_auth_json() =>
        CoreFixture.Verify(
            "Distribution rejects unsafe, private or unlisted payload: auth.json",
            0
        );

    [Fact]
    public Task Distribution_rejects_unsafe_private_or_unlisted_payload_credentials_json() =>
        CoreFixture.Verify(
            "Distribution rejects unsafe, private or unlisted payload: credentials.json",
            0
        );

    [Fact]
    public Task Distribution_rejects_unsafe_private_or_unlisted_payload_env() =>
        CoreFixture.Verify("Distribution rejects unsafe, private or unlisted payload: .env", 0);

    [Fact]
    public Task Distribution_rejects_unsafe_private_or_unlisted_payload_unlisted_txt() =>
        CoreFixture.Verify(
            "Distribution rejects unsafe, private or unlisted payload: unlisted.txt",
            0
        );

    [Fact]
    public Task A_stable_release_exposes_exactly_the_matching_Windows_x64_asset() =>
        CoreFixture.Verify("A stable release exposes exactly the matching Windows x64 asset", 0);

    [Fact]
    public Task Draft_and_prerelease_versions_are_never_offered_automatically() =>
        CoreFixture.Verify("Draft and prerelease versions are never offered automatically", 0);

    [Fact]
    public Task Remote_checking_rejects_malformed_or_unverifiable_release_metadata() =>
        CoreFixture.Verify("Remote checking rejects malformed or unverifiable release metadata", 0);

    [Fact]
    public Task Remote_checking_rejects_malformed_or_unverifiable_release_metadata_2() =>
        CoreFixture.Verify("Remote checking rejects malformed or unverifiable release metadata", 1);

    [Fact]
    public Task Remote_checking_rejects_malformed_or_unverifiable_release_metadata_3() =>
        CoreFixture.Verify("Remote checking rejects malformed or unverifiable release metadata", 2);

    [Fact]
    public Task Remote_checking_rejects_malformed_or_unverifiable_release_metadata_4() =>
        CoreFixture.Verify("Remote checking rejects malformed or unverifiable release metadata", 3);

    [Fact]
    public Task Remote_checking_rejects_malformed_or_unverifiable_release_metadata_5() =>
        CoreFixture.Verify("Remote checking rejects malformed or unverifiable release metadata", 4);

    [Fact]
    public Task Remote_checking_rejects_malformed_or_unverifiable_release_metadata_6() =>
        CoreFixture.Verify("Remote checking rejects malformed or unverifiable release metadata", 5);

    [Fact]
    public Task Public_release_checking_uses_only_the_fixed_repository_without_credentials() =>
        CoreFixture.Verify(
            "Public release checking uses only the fixed repository without credentials",
            0
        );

    [Fact]
    public Task An_unavailable_public_release_never_asks_for_CLI_authentication() =>
        CoreFixture.Verify("An unavailable public release never asks for CLI authentication", 0);

    [Fact]
    public Task Anonymous_metadata_downloads_enforce_their_size_limit_before_parsing() =>
        CoreFixture.Verify(
            "Anonymous metadata downloads enforce their size limit before parsing",
            0
        );

    [Fact]
    public Task Anonymous_asset_download_uses_the_fixed_repository_and_verified_asset_identifier_without_credentials() =>
        CoreFixture.Verify(
            "Anonymous asset download uses the fixed repository and verified asset identifier without credentials",
            0
        );

    [Fact]
    public Task Mismatched_archive_versions_are_rejected_and_their_temporary_files_removed() =>
        CoreFixture.Verify(
            "Mismatched archive versions are rejected and their temporary files removed",
            0
        );

    [Fact]
    public Task Anonymous_asset_download_uses_the_fixed_repository_and_verified_asset_identifier_without_credentials_2() =>
        CoreFixture.Verify(
            "Anonymous asset download uses the fixed repository and verified asset identifier without credentials",
            1
        );

    [Fact]
    public Task A_matching_GitHub_digest_and_archive_version_extract_a_verified_inert_update() =>
        CoreFixture.Verify(
            "A matching GitHub digest and archive version extract a verified inert update",
            0
        );

    [Fact]
    public Task Remote_checking_rejects_truncated_downloads_before_extraction() =>
        CoreFixture.Verify("Remote checking rejects truncated downloads before extraction", 0);
}
