using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class UiFailureBudgetTests
{
    [Fact]
    public void The_fourth_failure_within_a_minute_exhausts_the_budget()
    {
        var budget = new UiFailureBudget(new TestClock());
        Assert.False(budget.Record());
        Assert.False(budget.Record());
        Assert.False(budget.Record());
        Assert.True(budget.Record());
    }

    [Fact]
    public void Failures_leave_the_budget_at_the_one_minute_boundary()
    {
        var time = new TestClock();
        var budget = new UiFailureBudget(time);
        budget.Record();
        budget.Record();
        budget.Record();
        time.Timestamp = TimeSpan.TicksPerMinute;
        Assert.False(budget.Record());
    }

    sealed class TestClock : TimeProvider
    {
        public long Timestamp { get; set; }
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Timestamp;
    }
}
