using System.Net;
using System.Net.Http.Headers;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class ClaudeDirectProviderTests
{
    static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Requests_use_a_fixed_authenticated_destination_and_cache_repeated_refreshes()
    {
        var directNow = DateTimeOffset.UnixEpoch;
        var directPayload = UsageFixtures.DirectQuotaPayload(directNow);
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
            UsageFixtures.DirectCredential,
            () => directNow
        );
        var firstDirect = await directProvider.RefreshAsync(Cancel);
        var secondDirect = await directProvider.RefreshAsync(Cancel);
        Assert.True(
            directRequests == 1
                && correctDestination
                && firstDirect.Windows.Count == 3
                && secondDirect.UpdatedAt == firstDirect.UpdatedAt,
            "Direct quota connection sends only authenticated GET to its fixed destination and caches repeated refreshes"
        );
    }

    [Fact]
    public async Task Rate_limits_delay_the_next_request()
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
            UsageFixtures.DirectCredential,
            () => directNow
        );
        await throttledProvider.RefreshAsync(Cancel);
        directNow = directNow.AddMinutes(6);
        await throttledProvider.RefreshAsync(Cancel);
        Assert.True(
            throttledRequests == 1,
            "Desktop usage rate limiting enforces at least fifteen minutes of backoff"
        );
    }

    [Fact]
    public async Task Expired_authorization_shows_no_quota()
    {
        using var unauthorizedClient = new HttpClient(
            new QuotaTestHttpHandler(_ => new(HttpStatusCode.Unauthorized))
        );
        var reading = await new ClaudeDesktopDirectProvider(
            unauthorizedClient,
            UsageFixtures.DirectCredential
        ).RefreshAsync(Cancel);
        Assert.True(
            reading.Windows.Count == 0,
            "Expired Desktop authorization shows no cached quotas as current"
        );
    }

    [Fact]
    public async Task Temporary_server_failure_keeps_the_last_reading_marked_as_previous()
    {
        using var scenario = new QuotaRecovery();
        var goodQuota = await scenario.RefreshAsync();
        scenario.Status = HttpStatusCode.ServiceUnavailable;
        var offlineReading = await scenario.RefreshAfterAdvanceAsync();
        Assert.True(
            offlineReading.IsPreviousReading
                && offlineReading.Windows.SequenceEqual(goodQuota.Windows)
                && offlineReading.UpdatedAt == goodQuota.UpdatedAt,
            "Temporary server failure keeps the last reading explicitly marked as previous without changing its timestamp"
        );
    }

    [Fact]
    public async Task Retained_failure_readings_do_not_become_fresh_history()
    {
        using var scenario = new QuotaRecovery();
        await scenario.RefreshAsync();
        scenario.Status = HttpStatusCode.ServiceUnavailable;
        var offlineReading = await scenario.RefreshAfterAdvanceAsync();
        Assert.True(
            !UsageHistory.Append([], offlineReading, scenario.Now),
            "Retained failure readings cannot become fresh history samples or quota alerts"
        );
    }

    [Fact]
    public async Task Expired_authorization_clears_previously_retained_quotas()
    {
        using var scenario = new QuotaRecovery();
        await scenario.RefreshAsync();
        scenario.Status = HttpStatusCode.Unauthorized;
        Assert.True(
            (await scenario.RefreshAfterAdvanceAsync()).Windows.Count == 0,
            "Expired authorization clears previously retained quotas"
        );
    }

    [Fact]
    public async Task A_renewed_session_recovers_on_the_next_permitted_attempt()
    {
        using var scenario = new QuotaRecovery();
        await scenario.RefreshAsync();
        scenario.Status = HttpStatusCode.Unauthorized;
        await scenario.RefreshAfterAdvanceAsync();
        scenario.Status = HttpStatusCode.OK;
        Assert.True(
            (await scenario.RefreshAfterAdvanceAsync()).State == ConnectionState.Connected,
            "A renewed session recovers automatically on the next permitted attempt"
        );
    }

    [Fact]
    public async Task Network_loss_preserves_a_labelled_previous_reading()
    {
        using var scenario = new QuotaRecovery();
        await scenario.RefreshAsync();
        scenario.Offline = true;
        Assert.True(
            (await scenario.RefreshAfterAdvanceAsync()).IsPreviousReading,
            "Network loss preserves a labelled previous reading"
        );
    }

    [Fact]
    public async Task Malformed_upstream_json_cannot_replace_valid_percentages()
    {
        using var scenario = new QuotaRecovery();
        await scenario.RefreshAsync();
        scenario.BrokenPayload = true;
        Assert.True(
            (await scenario.RefreshAfterAdvanceAsync()).IsPreviousReading,
            "Malformed upstream JSON cannot replace valid percentages with invented values"
        );
    }

    [Fact]
    public async Task An_account_change_discards_the_previous_account_reading()
    {
        using var scenario = new QuotaRecovery();
        await scenario.RefreshAsync();
        scenario.BrokenPayload = true;
        scenario.Identity = "another-fixture-account";
        Assert.True(
            (await scenario.RefreshAfterAdvanceAsync()).Windows.Count == 0,
            "An account change discards the previous account reading even when the new response fails"
        );
    }

    [Fact]
    public async Task A_cancelled_request_does_not_start()
    {
        using var scenario = new QuotaRecovery();
        using var alreadyCancelled = new CancellationTokenSource();
        alreadyCancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            scenario.Provider.RefreshAsync(alreadyCancelled.Token)
        );
    }

    [Fact]
    public async Task A_long_server_retry_after_is_respected_without_premature_polling()
    {
        using var scenario = new RetryAfterScenario();
        await scenario.RefreshAsync();
        scenario.Now = scenario.Now.AddMinutes(61);
        await scenario.RefreshAsync();
        Assert.True(
            scenario.Calls == 1 && scenario.Provider.NextAttemptAt > scenario.Now,
            "Server Retry-After longer than an hour is respected without premature polling"
        );
    }

    [Fact]
    public async Task Polling_becomes_available_again_after_the_full_server_delay()
    {
        using var scenario = new RetryAfterScenario();
        await scenario.RefreshAsync();
        scenario.Now = scenario.Now.AddMinutes(61);
        await scenario.RefreshAsync();
        scenario.Now = scenario.Now.AddMinutes(60);
        await scenario.RefreshAsync();
        Assert.True(
            scenario.Calls == 2,
            "Polling becomes available again after the full server delay"
        );
    }

    /// <summary>
    /// Failure and recovery use fake credentials and a deterministic HTTP handler only.
    /// Each test owns its instance, so no state is shared.
    /// </summary>
    sealed class QuotaRecovery : IDisposable
    {
        readonly HttpClient http;
        readonly string payload;

        public DateTimeOffset Now { get; private set; } = DateTimeOffset.UtcNow;
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public bool BrokenPayload { get; set; }
        public bool Offline { get; set; }
        public string Identity { get; set; } = "fixture-account";
        public ClaudeDesktopDirectProvider Provider { get; }

        public QuotaRecovery()
        {
            payload = UsageFixtures.DirectQuotaPayload(Now);
            http = new HttpClient(
                new QuotaTestHttpHandler(_ =>
                {
                    if (Offline)
                        throw new HttpRequestException("Simulated network loss");
                    return new(Status)
                    {
                        Content = new StringContent(BrokenPayload ? "{broken" : payload),
                    };
                })
            );
            Provider = new ClaudeDesktopDirectProvider(
                http,
                () => new ClaudeDesktopCredential("fixture-secret", Identity),
                () => Now
            );
        }

        public Task<UsageSnapshot> RefreshAsync() => Provider.RefreshAsync(Cancel);

        public Task<UsageSnapshot> RefreshAfterAdvanceAsync()
        {
            Now = Now.AddMinutes(6);
            return RefreshAsync();
        }

        public void Dispose() => http.Dispose();
    }

    sealed class RetryAfterScenario : IDisposable
    {
        readonly HttpClient http;

        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public int Calls { get; private set; }
        public ClaudeDesktopDirectProvider Provider { get; }

        public RetryAfterScenario()
        {
            http = new HttpClient(
                new QuotaTestHttpHandler(_ =>
                {
                    Calls++;
                    var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                    response.Headers.RetryAfter = new RetryConditionHeaderValue(
                        TimeSpan.FromHours(2)
                    );
                    return response;
                })
            );
            Provider = new ClaudeDesktopDirectProvider(
                http,
                () => new ClaudeDesktopCredential("fixture-secret", "fixture-account"),
                () => Now
            );
        }

        public Task<UsageSnapshot> RefreshAsync() => Provider.RefreshAsync(Cancel);

        public void Dispose() => http.Dispose();
    }
}
