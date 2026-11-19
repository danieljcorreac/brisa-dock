using Xunit;

namespace Brisa.Tests;

public sealed class CoverageTests
{
    [Fact]
    public Task All_legacy_assertions_are_executed() => CoreFixture.VerifyCount(388);
}
