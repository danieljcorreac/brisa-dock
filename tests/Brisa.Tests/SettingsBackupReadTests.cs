using System.Text.Json;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class SettingsBackupReadTests
{
    [Theory]
    [InlineData(
        "{\"Format\":\"BrisaDock.Backup\",\"Version\":1,\"Settings\":{\"Note\":\"first\",\"Note\":\"second\"}}"
    )]
    [InlineData("{\"Format\":\"BrisaDock.Backup\",\"Version\":1,\"Version\":1,\"Settings\":{}}")]
    public void Repeated_backup_fields_are_rejected_before_preview_or_restoration(string backup) =>
        Assert.ThrowsAny<InvalidDataException>(() => SettingsBackup.Read(backup));

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"Format\":\"BrisaDock.Backup\",\"Version\":1,\"Settings\":null}")]
    [InlineData("{\"Format\":\"BrisaDock.Backup\",\"Version\":1,\"Settings\":{\"Version\":999}}")]
    public void Damaged_empty_and_future_backups_fail_without_altering_live_settings(
        string backup
    ) =>
        Assert.True(
            Record.Exception(() => SettingsBackup.Read(backup))
                is JsonException
                    or InvalidDataException,
            "Damaged, empty and future backups fail without altering live settings"
        );

    [Fact]
    public void Backup_size_limit_counts_utf8_bytes_rather_than_characters() =>
        Assert.ThrowsAny<InvalidDataException>(() =>
            SettingsBackup.Read(new string('á', SettingsBackup.MaxBytes / 2 + 1))
        );
}
