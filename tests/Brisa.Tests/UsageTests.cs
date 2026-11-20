using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class UsageTests
{
    [Fact]
    public void Network_providers_have_independent_initial_budgets()
    {
        var pollTime = DateTimeOffset.UnixEpoch;
        var poll = new UsagePollSchedule();
        Assert.True(
            poll.TryStart("claude-direct", pollTime, TimeSpan.FromMinutes(5), false)
                && poll.TryStart("codex", pollTime, TimeSpan.FromMinutes(5), false),
            "Claude and Codex have independent initial polling budgets"
        );
    }

    [Fact]
    public void In_flight_refresh_cannot_queue_a_duplicate()
    {
        var pollTime = DateTimeOffset.UnixEpoch;
        var poll = new UsagePollSchedule();
        Assert.True(poll.TryStart("codex", pollTime, TimeSpan.FromMinutes(5), false));
        Assert.True(
            !poll.TryStart("codex", pollTime.AddMinutes(10), TimeSpan.FromMinutes(5), true),
            "In-flight quota refresh cannot queue a duplicate even after its interval"
        );
    }

    [Fact]
    public void Manual_and_automatic_network_refreshes_follow_their_own_boundaries()
    {
        var pollTime = DateTimeOffset.UnixEpoch;
        var poll = new UsagePollSchedule();
        Assert.True(poll.TryStart("claude-direct", pollTime, TimeSpan.FromMinutes(5), false));
        Assert.True(poll.TryStart("codex", pollTime, TimeSpan.FromMinutes(5), false));
        poll.Complete("codex");
        poll.Complete("claude-direct");
        Assert.True(
            !poll.TryStart("codex", pollTime.AddSeconds(1), TimeSpan.FromMinutes(5), true)
                && !poll.TryStart("codex", pollTime.AddMinutes(2), TimeSpan.FromMinutes(5), false),
            "One-second ticks and early automatic refreshes do not trigger quota queries"
        );
        Assert.True(
            poll.TryStart("codex", pollTime.AddSeconds(30), TimeSpan.FromMinutes(5), true)
                && !poll.TryStart(
                    "claude-direct",
                    pollTime.AddSeconds(30),
                    TimeSpan.FromMinutes(5),
                    false
                ),
            "Manual Codex refresh becomes available after thirty seconds without refreshing Claude"
        );
        poll.Complete("codex");
        Assert.True(
            poll.TryStart("claude-direct", pollTime.AddMinutes(5), TimeSpan.FromMinutes(5), false),
            "Automatic quota refresh becomes due at its five-minute boundary"
        );
    }

    [Fact]
    public void Rate_limit_backoff_postpones_automatic_refresh()
    {
        var pollTime = DateTimeOffset.UnixEpoch;
        var poll = new UsagePollSchedule();
        Assert.True(poll.TryStart("claude-direct", pollTime, TimeSpan.FromMinutes(5), false));
        poll.Complete("claude-direct");
        poll.SetAutomaticDue("claude-direct", pollTime.AddMinutes(20));
        Assert.True(
            !poll.TryStart(
                "claude-direct",
                pollTime.AddMinutes(10),
                TimeSpan.FromMinutes(5),
                false
            ),
            "Provider rate-limit backoff also postpones its automatic scheduling"
        );
    }

    [Fact]
    public void File_only_polling_waits_thirty_seconds()
    {
        var pollTime = DateTimeOffset.UnixEpoch;
        var poll = new UsagePollSchedule();
        Assert.True(
            poll.TryStart("local-file", pollTime, TimeSpan.FromSeconds(30), false),
            "Local bridge polling uses its own file-only interval"
        );
        poll.Complete("local-file");
        Assert.True(
            !poll.TryStart("local-file", pollTime.AddSeconds(29), TimeSpan.FromSeconds(30), false)
                && poll.TryStart(
                    "local-file",
                    pollTime.AddSeconds(30),
                    TimeSpan.FromSeconds(30),
                    false
                ),
            "Local file polling waits thirty seconds without involving network providers"
        );
    }

    [Fact]
    public void Display_reset_rounds_without_delaying_expiry()
    {
        var midnightReset = DateTimeOffset.Parse("2026-11-21T22:59:59.999+00:00");
        var midnightWindow = new QuotaWindow("Semana", 67, midnightReset);
        Assert.True(
            midnightWindow.DisplayReset == DateTimeOffset.Parse("2026-11-21T23:00:00Z")
                && midnightWindow.Expired(midnightReset),
            "Reset display rounds the minute boundary without delaying actual expiry"
        );
        Assert.True(
            new QuotaWindow("Sesión", 2, null).DisplayReset == null
                && new QuotaWindow(
                    "Semana",
                    67,
                    DateTimeOffset.Parse("2026-11-21T23:00:00Z")
                ).DisplayReset == DateTimeOffset.Parse("2026-11-21T23:00:00Z"),
            "Missing or exact-minute reset dates are not fabricated or shifted"
        );
    }

    static string DirectQuotaFixture(DateTimeOffset directNow) =>
        JsonSerializer.Serialize(
            new
            {
                five_hour = new { utilization = 2, resets_at = directNow.AddHours(5) },
                seven_day = new { utilization = 67, resets_at = directNow.AddDays(7) },
                limits = new[]
                {
                    new
                    {
                        kind = "weekly_scoped",
                        percent = 26,
                        resets_at = directNow.AddDays(7),
                        scope = new { model = new { id = (string?)null, display_name = "Fable" } },
                    },
                },
            }
        );

    [Fact]
    public void Direct_parser_preserves_quota_windows_without_a_model_id()
    {
        var directNow = DateTimeOffset.UnixEpoch;
        using var directJson = JsonDocument.Parse(DirectQuotaFixture(directNow));
        var directParsed = UsageParser.ClaudeDirect(directJson.RootElement, directNow);
        Assert.True(
            directParsed
                .Windows.Select(w => w.UsedPercent)
                .SequenceEqual(new double[] { 2, 67, 26 })
                && directParsed.Windows[2].Label == "Fable"
                && directParsed.Windows.All(w => w.ResetsAt.HasValue),
            "Direct Desktop parser preserves session, week and Fable quotas with reset dates even when model ID is null"
        );
    }

    [Fact]
    public void Direct_parser_accepts_named_limits_without_duplicates()
    {
        var directNow = DateTimeOffset.UnixEpoch;
        using var limitsOnlyJson = JsonDocument.Parse(
            JsonSerializer.Serialize(
                new
                {
                    limits = new[]
                    {
                        new
                        {
                            kind = "session",
                            percent = 3,
                            resets_at = directNow.AddHours(5),
                        },
                        new
                        {
                            kind = "weekly_all",
                            percent = 68,
                            resets_at = directNow.AddDays(7),
                        },
                    },
                }
            )
        );
        Assert.True(
            UsageParser
                .ClaudeDirect(limitsOnlyJson.RootElement, directNow)
                .Windows.Select(w => w.UsedPercent)
                .SequenceEqual(new double[] { 3, 68 }),
            "Direct parser accepts named limits without duplicating legacy windows"
        );
    }

    [Fact]
    public void Direct_parser_rejects_malformed_and_invalid_percentages()
    {
        using var malformedQuotaJson = JsonDocument.Parse(
            "{\"five_hour\":{\"utilization\":101},\"limits\":[null,{\"kind\":\"weekly_scoped\",\"percent\":-1}]}"
        );
        Assert.True(
            UsageParser
                .ClaudeDirect(malformedQuotaJson.RootElement, DateTimeOffset.UnixEpoch)
                .Windows.Count == 0,
            "Direct parser rejects malformed and invalid percentages without inventing missing Fable usage"
        );
    }

    [Fact]
    public void Validates_fixture_desktop_sessions_and_authenticated_cache()
    {
        var directNow = DateTimeOffset.UtcNow;
        string CredentialKey(
            string account = "account",
            string org = "org",
            string host = "https://api.anthropic.com"
        ) => $"acct:{account}|code:{org}:{host}:user:profile user:inference";
        var credentialData = new Dictionary<string, object?>
        {
            [CredentialKey()] = new
            {
                token = "fixture-secret",
                expiresAt = directNow.AddHours(1).ToUnixTimeMilliseconds(),
            },
        };
        using var credentialJson = JsonDocument.Parse(JsonSerializer.Serialize(credentialData));
        var selectedCredential = ClaudeDesktopSession.Select(
            "account",
            [credentialJson.RootElement],
            directNow
        );
        Assert.True(
            selectedCredential.Identity == "account:org"
                && !selectedCredential.ToString().Contains("fixture-secret"),
            "Desktop credential selection matches the signed-in account and redacts its printable representation"
        );
        using var revokedCredential = JsonDocument.Parse(
            JsonSerializer.Serialize(new Dictionary<string, object?> { [CredentialKey()] = null })
        );
        try
        {
            ClaudeDesktopSession.Select(
                "account",
                [credentialJson.RootElement, revokedCredential.RootElement],
                directNow
            );
            Assert.Fail("Revoked Desktop credential must fail");
        }
        catch (ClaudeDesktopSessionException)
        {
            Assert.True(true, "V2 tombstones cannot resurrect a revoked V1 credential");
        }
        credentialData[CredentialKey(org: "other")] = new
        {
            token = "other-fixture-secret",
            expiresAt = directNow.AddHours(1).ToUnixTimeMilliseconds(),
        };
        using var ambiguousCredential = JsonDocument.Parse(
            JsonSerializer.Serialize(credentialData)
        );
        try
        {
            ClaudeDesktopSession.Select("account", [ambiguousCredential.RootElement], directNow);
            Assert.Fail("Ambiguous Desktop credential must fail");
        }
        catch (ClaudeDesktopSessionException)
        {
            Assert.True(true, "Desktop direct credentials reject multiple organizations");
        }
        using var wrongCredential = JsonDocument.Parse(
            JsonSerializer.Serialize(
                new Dictionary<string, object?>
                {
                    [CredentialKey(host: "https://other.example")] = new
                    {
                        token = "fixture-secret",
                        expiresAt = directNow.AddHours(1).ToUnixTimeMilliseconds(),
                    },
                }
            )
        );
        try
        {
            ClaudeDesktopSession.Select("account", [wrongCredential.RootElement], directNow);
            Assert.Fail("Foreign credential host must fail");
        }
        catch (ClaudeDesktopSessionException)
        {
            Assert.True(true, "Desktop credential selector rejects tokens for a different host");
        }
        try
        {
            ClaudeDesktopSession.Select("other-account", [credentialJson.RootElement], directNow);
            Assert.Fail("Wrong account must fail");
        }
        catch (ClaudeDesktopSessionException)
        {
            Assert.True(true, "Desktop direct connection never selects another signed-in account");
        }
        var aesKey = RandomNumberGenerator.GetBytes(32);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var clear = Encoding.UTF8.GetBytes(credentialJson.RootElement.GetRawText());
        var cipher = new byte[clear.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(aesKey, 16))
            aes.Encrypt(nonce, clear, cipher, tag);
        var cacheBytes = "v10"u8.ToArray().Concat(nonce).Concat(cipher).Concat(tag).ToArray();
        using (
            var decrypted = ClaudeDesktopSession.DecryptCache(
                Convert.ToBase64String(cacheBytes),
                aesKey
            )
        )
            Assert.True(
                ClaudeDesktopSession.Select("account", [decrypted.RootElement], directNow).Identity
                    == "account:org",
                "Desktop AES-GCM cache decrypts only an authenticated payload and retains readable JSON after buffer cleanup"
            );
        cacheBytes[^1] ^= 1;
        try
        {
            using var invalid = ClaudeDesktopSession.DecryptCache(
                Convert.ToBase64String(cacheBytes),
                aesKey
            );
            Assert.Fail("Tampered cache must fail");
        }
        catch (CryptographicException)
        {
            Assert.True(true, "Tampered Desktop credential caches fail authentication");
        }
        CryptographicOperations.ZeroMemory(aesKey);
        CryptographicOperations.ZeroMemory(clear);
    }

    static ClaudeDesktopCredential DirectCredentialFixture() =>
        new("fixture-secret", "account:org");

    [Fact]
    public async Task Direct_quota_requests_use_fixed_destination_and_cache_repeated_refreshes()
    {
        var directNow = DateTimeOffset.UnixEpoch;
        var directPayload = DirectQuotaFixture(directNow);
        int directRequests = 0;
        bool correctDestination = true;
        using var directClient = new HttpClient(
            new QuotaTestHttpHandler(request =>
            {
                directRequests++;
                correctDestination &=
                    request.Method == HttpMethod.Get
                    && request.RequestUri!.AbsoluteUri
                        == "https://api.anthropic.com/api/oauth/usage"
                    && request.Headers.Authorization?.Parameter == "fixture-secret";
                return new(HttpStatusCode.OK) { Content = new StringContent(directPayload) };
            })
        );
        var directProvider = new ClaudeDesktopDirectProvider(
            directClient,
            DirectCredentialFixture,
            () => directNow
        );
        var firstDirect = await directProvider.RefreshAsync(TestContext.Current.CancellationToken);
        var secondDirect = await directProvider.RefreshAsync(TestContext.Current.CancellationToken);
        Assert.True(
            directRequests == 1
                && correctDestination
                && firstDirect.Windows.Count == 3
                && secondDirect.UpdatedAt == firstDirect.UpdatedAt,
            "Direct quota connection sends only authenticated GET to its fixed destination and caches repeated refreshes"
        );
    }

    [Fact]
    public async Task Direct_quota_rate_limits_delay_the_next_request()
    {
        var directNow = DateTimeOffset.UnixEpoch;
        int throttledRequests = 0;
        using var throttledClient = new HttpClient(
            new QuotaTestHttpHandler(_ =>
            {
                throttledRequests++;
                return new(HttpStatusCode.TooManyRequests);
            })
        );
        var throttledProvider = new ClaudeDesktopDirectProvider(
            throttledClient,
            DirectCredentialFixture,
            () => directNow
        );
        await throttledProvider.RefreshAsync(TestContext.Current.CancellationToken);
        directNow = directNow.AddMinutes(6);
        await throttledProvider.RefreshAsync(TestContext.Current.CancellationToken);
        Assert.True(
            throttledRequests == 1,
            "Desktop usage rate limiting enforces at least fifteen minutes of backoff"
        );
    }

    [Fact]
    public async Task Expired_desktop_authorization_does_not_show_quota()
    {
        using var unauthorizedClient = new HttpClient(
            new QuotaTestHttpHandler(_ => new(HttpStatusCode.Unauthorized))
        );
        Assert.True(
            (
                await new ClaudeDesktopDirectProvider(
                    unauthorizedClient,
                    DirectCredentialFixture
                ).RefreshAsync(TestContext.Current.CancellationToken)
            )
                .Windows
                .Count == 0,
            "Expired Desktop authorization shows no cached quotas as current"
        );
    }

    [Fact]
    public void Restoring_a_backup_does_not_grant_desktop_session_access()
    {
        var preservedConsent = new DockSettings { ClaudeDesktopDirect = false };
        SettingsBackup.Apply(preservedConsent, new DockSettings { ClaudeDesktopDirect = true });
        Assert.True(
            !preservedConsent.ClaudeDesktopDirect,
            "Portable backup restoration cannot silently grant Desktop session access"
        );
    }

    static readonly DateTimeOffset desktopNow = DateTimeOffset.FromUnixTimeMilliseconds(
        1794823200000
    );

    sealed record DesktopSample(long t, string org, object u);

    static DesktopSample CurrentDesktopSample() =>
        new(
            desktopNow.AddMinutes(-2).ToUnixTimeMilliseconds(),
            "fixture-org",
            new { fh = 0, sd = 60 }
        );

    static UsageSnapshot DesktopParse(object[] samples, object? version = null)
    {
        using var json = JsonDocument.Parse(
            JsonSerializer.Serialize(new { version = version ?? (object)2, samples })
        );
        return ClaudeDesktopProvider.Parse(json.RootElement, desktopNow);
    }

    [Fact]
    public void Desktop_history_keeps_real_zero_and_does_not_invent_resets()
    {
        var desktopReading = DesktopParse([CurrentDesktopSample()]);
        Assert.True(
            desktopReading.State == ConnectionState.Connected
                && desktopReading.Windows.Count == 2
                && desktopReading.Windows[0].UsedPercent == 0
                && desktopReading.Windows[1].UsedPercent == 60
                && desktopReading.Windows.All(w => w.ResetsAt == null),
            "Desktop quota reads real zero and weekly percentages without inventing reset dates"
        );
    }

    [Fact]
    public void Desktop_history_preserves_age_and_selects_the_latest_timestamp()
    {
        var desktopSample = CurrentDesktopSample();
        var oldDesktop = desktopSample with
        {
            t = desktopNow.AddMinutes(-16).ToUnixTimeMilliseconds(),
        };
        Assert.True(
            DesktopParse([oldDesktop]).State == ConnectionState.Stale,
            "Old Desktop quota remains visibly stale instead of becoming a fresh reading"
        );
        Assert.True(
            DesktopParse([desktopSample, oldDesktop]).UpdatedAt
                == DesktopParse([desktopSample]).UpdatedAt,
            "Desktop selects the latest sample by timestamp rather than file order"
        );
    }

    [Fact]
    public void Desktop_history_rejects_multiple_organizations()
    {
        var desktopSample = CurrentDesktopSample();
        Assert.True(
            DesktopParse([desktopSample, desktopSample with { org = "other-org" }]).State
                == ConnectionState.Unavailable,
            "Desktop refuses ambiguous histories from multiple organizations"
        );
    }

    [Theory]
    [InlineData("2")]
    [InlineData(3)]
    public void Desktop_history_rejects_unsupported_versions(object version) =>
        Assert.Equal(
            ConnectionState.Unavailable,
            DesktopParse([CurrentDesktopSample()], version).State
        );

    [Fact]
    public void Desktop_history_rejects_invalid_percentages_and_omits_missing_windows()
    {
        var desktopSample = CurrentDesktopSample();
        Assert.True(
            DesktopParse([desktopSample with { u = new { fh = -1, sd = 101 } }]).Windows.Count == 0,
            "Desktop rejects percentages outside the valid range"
        );
        Assert.True(
            DesktopParse([desktopSample with { u = new { sd = 42 } }]).Windows.Count == 1
                && DesktopParse([]).Windows.Count == 0,
            "Missing Desktop windows remain missing rather than appearing as zero"
        );
    }

    [Fact]
    public void Desktop_history_ignores_future_samples()
    {
        Assert.True(
            DesktopParse([
                CurrentDesktopSample() with
                {
                    t = desktopNow.AddHours(1).ToUnixTimeMilliseconds(),
                },
            ]).Windows.Count == 0,
            "Desktop ignores implausible future timestamps"
        );
    }

    [Fact]
    public void Claude_source_selection_round_trips_and_backup_keeps_local_selection()
    {
        var sourceSettings = new DockSettings { ClaudeSource = ClaudeSource.Desktop };
        sourceSettings.Normalize();
        Assert.True(
            JsonSerializer
                .Deserialize<DockSettings>(JsonSerializer.Serialize(sourceSettings))!
                .ClaudeSource == ClaudeSource.Desktop,
            "Claude source selection survives settings roundtrip"
        );
        sourceSettings = JsonSerializer.Deserialize<DockSettings>(
            "{\"ClaudeSource\":\"unknown\"}"
        )!;
        sourceSettings.Normalize();
        Assert.True(
            sourceSettings.ClaudeSource == ClaudeSource.Code,
            "Unknown Claude sources fall back to the existing Code connector"
        );
        var restoreConnection = new DockSettings { ClaudeSource = ClaudeSource.Off };
        SettingsBackup.Apply(
            restoreConnection,
            new DockSettings { ClaudeSource = ClaudeSource.Desktop }
        );
        Assert.True(
            restoreConnection.ClaudeSource == ClaudeSource.Off,
            "Restoring a backup cannot silently enable the Desktop quota reader"
        );
    }

    [Fact]
    public void Desktop_history_retains_source_without_duplicate_samples()
    {
        var desktopReading = DesktopParse([CurrentDesktopSample()]);
        var sourceHistory = new List<QuotaSample>();
        UsageHistory.Append(sourceHistory, desktopReading, desktopNow);
        UsageHistory.Append(sourceHistory, desktopReading, desktopNow.AddMinutes(1));
        Assert.True(
            sourceHistory.Count == 2 && sourceHistory.All(s => s.Source == desktopReading.Source),
            "Repeated Desktop polls retain source attribution without duplicating unchanged samples"
        );
    }

    [Fact]
    public void Quota_trends_keep_claude_sources_separate()
    {
        var sourceTrend = UsageHistory.Trend(
            [
                new("claude", "Sesión", 20, desktopNow, null, "Code"),
                new("claude", "Sesión", 21, desktopNow.AddMinutes(1), null, "Desktop"),
            ],
            "claude",
            "Sesión"
        );
        Assert.True(
            sourceTrend.Count == 2,
            "Quota graphs separate samples from different Claude sources"
        );
    }

    [Fact]
    public void Preserves_history_and_local_day_boundaries()
    {
        var localDay = DateTime.Today;
        var localEvent = new CalendarEvent(
            "fixture",
            "Event",
            new DateTimeOffset(localDay.AddHours(9)),
            new DateTimeOffset(localDay.AddHours(10)),
            Reminder: true
        );
        var trendAt = DateTimeOffset.UtcNow;
        QuotaSample[] trendFixture =
        [
            new("claude", "weekly", 10, trendAt, trendAt.AddDays(1)),
            new("claude", "weekly", 20, trendAt.AddMinutes(1), trendAt.AddDays(1)),
            new("claude", "weekly", 5, trendAt.AddMinutes(2), trendAt.AddDays(8)),
            new("claude", "weekly", double.NaN, trendAt.AddMinutes(3), null),
            new("codex", "weekly", 90, trendAt, null),
        ];
        var trendSegments = UsageHistory.Trend(trendFixture.Reverse(), "claude", "weekly");
        Assert.True(
            trendSegments.Count == 2
                && trendSegments[0].Count == 2
                && trendSegments[1].Single().UsedPercent == 5,
            "Quota trend orders real readings and splits at reset changes without mixing providers or invalid values"
        );
        Assert.True(
            UsageHistory.Trend([], "claude", "weekly").Count == 0
                && UsageHistory.Trend(trendFixture.Take(1), "claude", "weekly").Single().Count == 1,
            "Empty and single-reading quota trends preserve missing data without manufacturing a curve"
        );
        Assert.True(
            UsageHistory
                .Trend(
                    Enumerable
                        .Range(0, 100)
                        .Select(i => new QuotaSample(
                            "claude",
                            "weekly",
                            i,
                            trendAt.AddMinutes(i),
                            null
                        )),
                    "claude",
                    "weekly"
                )
                .SelectMany(s => s)
                .Count() == 80,
            "Quota chart bounds retained points while preserving chronological order"
        );
        Assert.True(
            CalendarEvents.OccursOn(localEvent, localDay)
                && !CalendarEvents.OccursOn(localEvent, localDay.AddDays(1)),
            "Calendar events occur only on overlapping local dates"
        );
        var allDayEvent = localEvent with
        {
            Start = new DateTimeOffset(localDay),
            End = new DateTimeOffset(localDay.AddDays(1)),
            AllDay = true,
        };
        Assert.True(
            CalendarEvents.OccursOn(allDayEvent, localDay)
                && !CalendarEvents.OccursOn(allDayEvent, localDay.AddDays(1)),
            "All-day event end is exclusive at midnight"
        );
        Assert.True(
            CalendarEvents.ReminderDue(localEvent, localEvent.Start.AddMinutes(-15))
                && !CalendarEvents.ReminderDue(localEvent, localEvent.Start.AddMinutes(-16))
                && !CalendarEvents.ReminderDue(
                    localEvent with
                    {
                        ReminderSent = true,
                    },
                    localEvent.Start
                )
                && !CalendarEvents.ReminderDue(localEvent, localEvent.End),
            "Calendar reminders respect lead time, sent state and event expiry"
        );
        Assert.True(
            !CalendarEvents.OccursOn(localEvent with { Archived = true }, localDay)
                && CalendarEvents
                    .Normalize([
                        localEvent,
                        localEvent,
                        localEvent with
                        {
                            Id = "invalid",
                            End = localEvent.Start,
                        },
                    ])
                    .Count == 1,
            "Calendar archive and normalization preserve valid unique events"
        );
        var history = new List<QuotaSample>();
        var historyTime = DateTimeOffset.UtcNow;
        var realFixture = new UsageSnapshot(
            "claude",
            ConnectionState.Connected,
            "",
            "fixture",
            historyTime,
            [new("5 h", 80, historyTime.AddHours(2))]
        );
        Assert.True(
            UsageHistory.Append(history, realFixture, historyTime)
                && !UsageHistory.Append(history, realFixture, historyTime.AddMinutes(2))
                && history.Count == 1,
            "Quota history avoids duplicate unchanged readings"
        );
        Assert.True(
            !UsageHistory.Append(
                history,
                realFixture with
                {
                    State = ConnectionState.Error,
                },
                historyTime
            ) && !UsageHistory.Append(history, realFixture, historyTime.AddMinutes(20)),
            "Quota history never records disconnected or stale readings as fresh"
        );
        Assert.True(
            UsageHistory.AlertKey("claude", realFixture.Windows[0])
                != UsageHistory.AlertKey(
                    "claude",
                    realFixture.Windows[0] with
                    {
                        ResetsAt = historyTime.AddHours(3),
                    }
                ),
            "Quota alert identity changes at a new reset window"
        );
    }

    [Fact]
    public void Parses_and_labels_quota_windows()
    {
        UsageSnapshot Codex(string text)
        {
            using var json = JsonDocument.Parse(text);
            return UsageParser.Codex(json.RootElement, DateTimeOffset.FromUnixTimeSeconds(1000));
        }
        UsageSnapshot Claude(string text)
        {
            using var json = JsonDocument.Parse(text);
            return UsageParser.ClaudeStatusLine(
                json.RootElement,
                DateTimeOffset.FromUnixTimeSeconds(1000)
            );
        }

        var quota = Codex(
            """{"rateLimits":{"primary":{"usedPercent":23,"windowDurationMins":300,"resetsAt":2000},"secondary":{"usedPercent":61,"windowDurationMins":10080,"resetsAt":5000}}}"""
        );
        Assert.True(
            quota.State == ConnectionState.Connected
                && quota.Windows.Count == 2
                && quota.Windows[0].UsedPercent == 23
                && quota.Windows[1].Label == "Semana",
            "Codex windows and percentages"
        );
        Assert.True(
            quota.WithFreshness(DateTimeOffset.FromUnixTimeSeconds(2001)).State
                == ConnectionState.Stale,
            "Expired quota is stale, never reset to zero"
        );
        Assert.True(
            quota.WithFreshness(DateTimeOffset.FromUnixTimeSeconds(1950)).State
                == ConnectionState.Stale,
            "Old readings are marked stale"
        );
        var multi = Codex(
            """{"rateLimitsByLimitId":{"codex":{"primary":{"usedPercent":42,"windowDurationMins":60,"resetsAt":9999}}},"rateLimits":{"primary":{"usedPercent":5}}}"""
        );
        Assert.True(
            multi.Windows[0].UsedPercent == 42,
            "Prefer Codex named bucket over legacy view"
        );
        Assert.True(
            Codex("""{"rateLimits":null}""").State == ConnectionState.Unavailable,
            "Null quota is unavailable"
        );
        Assert.True(
            Codex(
                """{"rateLimits":{"primary":{"usedPercent":null},"secondary":{"usedPercent":101}}}"""
            ).Windows.Count == 0,
            "Reject invalid percentages"
        );
        var claude = Claude(
            """{"rate_limits":{"five_hour":{"used_percentage":12.5,"resets_at":3000},"seven_day":{"used_percentage":76,"resets_at":5000}},"session_id":"private","transcript_path":"private"}"""
        );
        Assert.True(
            claude.Windows.Count == 2
                && claude.Windows[0].UsedPercent == 12.5
                && claude.Source.Contains("statusLine"),
            "Claude official statusLine fields"
        );
        Assert.True(
            !JsonSerializer.Serialize(claude).Contains("private"),
            "Snapshot excludes session and transcript metadata"
        );
        Assert.True(
            Claude(
                """{"rate_limits":{"five_hour":null,"seven_day":{"used_percentage":0,"resets_at":null}}}"""
            ).Windows.Count == 1,
            "Independent Claude windows and unknown reset"
        );
        Assert.True(
            Claude("{}").State == ConnectionState.Unavailable,
            "Missing data is unavailable, not zero usage"
        );
        Assert.True(
            Claude("null").State == ConnectionState.Unavailable
                && Codex("[]").State == ConnectionState.Unavailable,
            "Unexpected JSON shapes do not crash parsers"
        );
        using (
            var weatherJson = JsonDocument.Parse(
                """{"current":{"temperature_2m":18.4,"weather_code":2,"is_day":1},"daily":{"temperature_2m_max":[21.5],"temperature_2m_min":[11.2]}}"""
            )
        )
        {
            var reading = OpenMeteoWeather.Parse(weatherJson.RootElement, DateTimeOffset.Now);
            Assert.True(
                reading.Temperature == 18.4
                    && reading.Low == 11.2
                    && reading.High == 21.5
                    && reading.Description == "Parcialmente nublado",
                "Weather current and daily fields with WMO description"
            );
        }
        using (
            var weatherJson = JsonDocument.Parse(
                """{"current":{"temperature_2m":-2,"weather_code":71},"daily":{"temperature_2m_min":[null]}}"""
            )
        )
            Assert.True(
                OpenMeteoWeather.Parse(weatherJson.RootElement, DateTimeOffset.Now).Low == null,
                "Missing forecast data remains unknown"
            );
        try
        {
            using var invalid = JsonDocument.Parse("{}");
            OpenMeteoWeather.Parse(invalid.RootElement, DateTimeOffset.Now);
            Assert.Fail("Missing temperature should fail");
        }
        catch (JsonException)
        {
            Assert.True(true, "Weather does not manufacture temperature when unavailable");
        }
    }

    [Fact]
    public async Task Negotiates_the_Codex_protocol()
    {
        var fakeExecutable = Path.Combine(
            AppContext.BaseDirectory,
            "codex-fixture",
            "Brisa.Checks.exe"
        );
        if (OperatingSystem.IsWindows())
        {
            var throughProtocol = await new CodexUsageProvider(fakeExecutable).RefreshAsync(
                TestContext.Current.CancellationToken
            );
            Assert.True(
                throughProtocol.State == ConnectionState.Connected
                    && throughProtocol.Windows[0].UsedPercent == 37,
                "Codex stdio initialize/initialized/account read protocol against isolated fake process"
            );
            const string versionFixture = "BRISA_TEST_CODEX_VERSION";
            var previousVersionFixture = Environment.GetEnvironmentVariable(versionFixture);
            try
            {
                Environment.SetEnvironmentVariable(
                    versionFixture,
                    typeof(CodexUsageProvider)
                        .Assembly.GetCustomAttributes(
                            typeof(System.Reflection.AssemblyInformationalVersionAttribute),
                            false
                        )
                        .Cast<System.Reflection.AssemblyInformationalVersionAttribute>()
                        .Single()
                        .InformationalVersion
                );
                var versioned = await new CodexUsageProvider(fakeExecutable).RefreshAsync(
                    TestContext.Current.CancellationToken
                );
                Assert.True(
                    versioned.State == ConnectionState.Connected,
                    "Codex initialize sends the Brisa assembly version to the isolated process"
                );
            }
            finally
            {
                Environment.SetEnvironmentVariable(versionFixture, previousVersionFixture);
            }
        }
    }

    [Fact]
    public async Task Recovers_from_quota_and_identity_failures()
    {
        // Failure and recovery use fake credentials and a deterministic HTTP handler only.
        var directNow = DateTimeOffset.UtcNow;
        var directPayload = JsonSerializer.Serialize(
            new
            {
                five_hour = new { utilization = 2, resets_at = directNow.AddHours(5) },
                seven_day = new { utilization = 67, resets_at = directNow.AddDays(7) },
                limits = new[]
                {
                    new
                    {
                        kind = "weekly_scoped",
                        percent = 26,
                        resets_at = directNow.AddDays(7),
                        scope = new { model = new { id = (string?)null, display_name = "Fable" } },
                    },
                },
            }
        );
        var recoveryNow = directNow;
        HttpStatusCode nextStatus = HttpStatusCode.OK;
        bool brokenPayload = false,
            offlineQuota = false;
        string quotaIdentity = "fixture-account";
        using var recoveryHttp = new HttpClient(
            new QuotaTestHttpHandler(_ =>
            {
                if (offlineQuota)
                    throw new HttpRequestException("Simulated network loss");
                return new(nextStatus)
                {
                    Content = new StringContent(brokenPayload ? "{broken" : directPayload),
                };
            })
        );
        var recoveryProvider = new ClaudeDesktopDirectProvider(
            recoveryHttp,
            () => new ClaudeDesktopCredential("fixture-secret", quotaIdentity),
            () => recoveryNow
        );
        var goodQuota = await recoveryProvider.RefreshAsync(TestContext.Current.CancellationToken);
        nextStatus = HttpStatusCode.ServiceUnavailable;
        recoveryNow = recoveryNow.AddMinutes(6);
        var offlineReading = await recoveryProvider.RefreshAsync(
            TestContext.Current.CancellationToken
        );
        Assert.True(
            offlineReading.IsPreviousReading
                && offlineReading.Windows.SequenceEqual(goodQuota.Windows)
                && offlineReading.UpdatedAt == goodQuota.UpdatedAt,
            "Temporary server failure keeps the last reading explicitly marked as previous without changing its timestamp"
        );
        var failureHistory = new List<QuotaSample>();
        Assert.True(
            !UsageHistory.Append(failureHistory, offlineReading, recoveryNow),
            "Retained failure readings cannot become fresh history samples or quota alerts"
        );
        nextStatus = HttpStatusCode.Unauthorized;
        recoveryNow = recoveryNow.AddMinutes(6);
        Assert.True(
            (await recoveryProvider.RefreshAsync(TestContext.Current.CancellationToken))
                .Windows
                .Count == 0,
            "Expired authorization clears previously retained quotas"
        );
        nextStatus = HttpStatusCode.OK;
        recoveryNow = recoveryNow.AddMinutes(6);
        Assert.True(
            (await recoveryProvider.RefreshAsync(TestContext.Current.CancellationToken)).State
                == ConnectionState.Connected,
            "A renewed session recovers automatically on the next permitted attempt"
        );
        offlineQuota = true;
        recoveryNow = recoveryNow.AddMinutes(6);
        Assert.True(
            (
                await recoveryProvider.RefreshAsync(TestContext.Current.CancellationToken)
            ).IsPreviousReading,
            "Network loss preserves a labelled previous reading"
        );
        offlineQuota = false;
        brokenPayload = true;
        recoveryNow = recoveryNow.AddMinutes(6);
        Assert.True(
            (
                await recoveryProvider.RefreshAsync(TestContext.Current.CancellationToken)
            ).IsPreviousReading,
            "Malformed upstream JSON cannot replace valid percentages with invented values"
        );
        quotaIdentity = "another-fixture-account";
        recoveryNow = recoveryNow.AddMinutes(6);
        Assert.True(
            (await recoveryProvider.RefreshAsync(TestContext.Current.CancellationToken))
                .Windows
                .Count == 0,
            "An account change discards the previous account reading even when the new response fails"
        );
        using var alreadyCancelled = new CancellationTokenSource();
        alreadyCancelled.Cancel();
        try
        {
            await recoveryProvider.RefreshAsync(alreadyCancelled.Token);
            Assert.Fail("A cancelled quota request should not start");
        }
        catch (OperationCanceledException)
        {
            Assert.True(
                true,
                "Quota cancellation propagates without starting a request or replacing the last snapshot"
            );
        }
        foreach (
            var malformedBackup in new[]
            {
                "{\"Format\":\"BrisaDock.Backup\",\"Version\":1,\"Settings\":{\"Note\":\"first\",\"Note\":\"second\"}}",
                "{\"Format\":\"BrisaDock.Backup\",\"Version\":1,\"Version\":1,\"Settings\":{}}",
            }
        )
        {
            try
            {
                SettingsBackup.Read(malformedBackup);
                Assert.Fail("Ambiguous backup should be rejected");
            }
            catch (InvalidDataException)
            {
                Assert.True(
                    true,
                    "Repeated backup fields are rejected before preview or restoration"
                );
            }
        }
        foreach (
            var malformedBackup in new[]
            {
                "{",
                "null",
                "[]",
                "{\"Format\":\"BrisaDock.Backup\",\"Version\":1,\"Settings\":null}",
                "{\"Format\":\"BrisaDock.Backup\",\"Version\":1,\"Settings\":{\"Version\":999}}",
            }
        )
        {
            try
            {
                SettingsBackup.Read(malformedBackup);
                Assert.Fail("Damaged or unsupported backup should be rejected");
            }
            catch (Exception e) when (e is JsonException or InvalidDataException)
            {
                Assert.True(
                    true,
                    "Damaged, empty and future backups fail without altering live settings"
                );
            }
        }
    }

    [Fact]
    public async Task Honors_direct_provider_backoff_and_cancellation()
    {
        var backoffNow = DateTimeOffset.UtcNow;
        int longBackoffCalls = 0;
        using var longBackoffHttp = new HttpClient(
            new QuotaTestHttpHandler(_ =>
            {
                longBackoffCalls++;
                var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(
                    TimeSpan.FromHours(2)
                );
                return response;
            })
        );
        var longBackoffProvider = new ClaudeDesktopDirectProvider(
            longBackoffHttp,
            () => new ClaudeDesktopCredential("fixture-secret", "fixture-account"),
            () => backoffNow
        );
        await longBackoffProvider.RefreshAsync(TestContext.Current.CancellationToken);
        backoffNow = backoffNow.AddMinutes(61);
        await longBackoffProvider.RefreshAsync(TestContext.Current.CancellationToken);
        Assert.True(
            longBackoffCalls == 1 && longBackoffProvider.NextAttemptAt > backoffNow,
            "Server Retry-After longer than an hour is respected without premature polling"
        );
        backoffNow = backoffNow.AddMinutes(60);
        await longBackoffProvider.RefreshAsync(TestContext.Current.CancellationToken);
        Assert.True(
            longBackoffCalls == 2,
            "Polling becomes available again after the full server delay"
        );
        try
        {
            SettingsBackup.Read(new string('á', SettingsBackup.MaxBytes / 2 + 1));
            Assert.Fail("UTF8 limit must count bytes");
        }
        catch (InvalidDataException)
        {
            Assert.True(true, "Backup size limit counts UTF8 bytes rather than characters");
        }
    }

    [Fact]
    public async Task Bounds_Codex_protocol_failures()
    {
        var fakeExecutable = Path.Combine(
            AppContext.BaseDirectory,
            "codex-fixture",
            "Brisa.Checks.exe"
        );
        if (
            fakeExecutable is { } fakeCodexPath
            && Path.GetFileNameWithoutExtension(fakeCodexPath) != "dotnet"
        )
        {
            string? originalReplyMode = Environment.GetEnvironmentVariable(
                "BRISA_TEST_CODEX_REPLY"
            );
            try
            {
                foreach (string mode in new[] { "error", "malformed", "exit" })
                {
                    Environment.SetEnvironmentVariable("BRISA_TEST_CODEX_REPLY", mode);
                    var failedCodex = await new CodexUsageProvider(fakeCodexPath).RefreshAsync(
                        TestContext.Current.CancellationToken
                    );
                    Assert.True(
                        failedCodex.State == ConnectionState.Error
                            && failedCodex.Windows.Count == 0
                            && failedCodex.Notice == UsageNotice.CodexRequestFailed
                            && !Brisa
                                .WinUI.UsageNoticeText.Describe(failedCodex)
                                .Contains("fixture"),
                        "Codex protocol failure is bounded, clears unavailable quotas and uses a local message: "
                            + mode
                    );
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable("BRISA_TEST_CODEX_REPLY", originalReplyMode);
            }
        }
    }
}
