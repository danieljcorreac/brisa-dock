using System.Reflection;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

/// <summary>
/// The fixture process reads its behavior from environment variables. Keeping every test that
/// sets them in this class makes xUnit run them one at a time, and each test restores the
/// previous value.
/// </summary>
public sealed class CodexProtocolTests
{
    const string VersionVariable = "BRISA_TEST_CODEX_VERSION";
    const string ReplyVariable = "BRISA_TEST_CODEX_REPLY";

    static readonly string FakeExecutable = Path.Combine(
        AppContext.BaseDirectory,
        "codex-fixture",
        "Brisa.Checks.exe"
    );

    static async Task<UsageSnapshot> RefreshWithAsync(string? variable, string? value)
    {
        string? previous = variable is null ? null : Environment.GetEnvironmentVariable(variable);
        try
        {
            if (variable is not null)
                Environment.SetEnvironmentVariable(variable, value);
            return await new CodexUsageProvider(FakeExecutable).RefreshAsync(
                TestContext.Current.CancellationToken
            );
        }
        finally
        {
            if (variable is not null)
                Environment.SetEnvironmentVariable(variable, previous);
        }
    }

    [Fact]
    public async Task Initialize_initialized_and_account_read_run_against_the_isolated_process()
    {
        if (!OperatingSystem.IsWindows())
            return;
        var throughProtocol = await RefreshWithAsync(null, null);
        Assert.True(
            throughProtocol.State == ConnectionState.Connected
                && throughProtocol.Windows[0].UsedPercent == 37,
            "Codex stdio initialize/initialized/account read protocol against isolated fake process"
        );
    }

    [Fact]
    public async Task Initialize_sends_the_brisa_assembly_version()
    {
        if (!OperatingSystem.IsWindows())
            return;
        string version = typeof(CodexUsageProvider)
            .Assembly.GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false)
            .Cast<AssemblyInformationalVersionAttribute>()
            .Single()
            .InformationalVersion;
        var versioned = await RefreshWithAsync(VersionVariable, version);
        Assert.True(
            versioned.State == ConnectionState.Connected,
            "Codex initialize sends the Brisa assembly version to the isolated process"
        );
    }

    [Theory]
    [InlineData("error")]
    [InlineData("malformed")]
    [InlineData("exit")]
    public async Task Protocol_failures_are_bounded_clear_quotas_and_use_a_local_message(
        string mode
    )
    {
        if (Path.GetFileNameWithoutExtension(FakeExecutable) == "dotnet")
            return;
        var failedCodex = await RefreshWithAsync(ReplyVariable, mode);
        Assert.True(
            failedCodex.State == ConnectionState.Error
                && failedCodex.Windows.Count == 0
                && failedCodex.Notice == UsageNotice.CodexRequestFailed
                && !Brisa.WinUI.UsageNoticeText.Describe(failedCodex).Contains("fixture"),
            "Codex protocol failure is bounded, clears unavailable quotas and uses a local message: "
                + mode
        );
    }
}
