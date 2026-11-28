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

    [Fact]
    public void The_fourth_distinct_failure_asks_to_exit()
    {
        var budget = new UiFailureBudget(new TestClock());
        for (int i = 0; i < 3; i++)
            Assert.Equal(
                UiFailureResponse.Continue,
                budget.Handle(new InvalidOperationException())
            );
        Assert.Equal(UiFailureResponse.Exit, budget.Handle(new InvalidOperationException()));
    }

    [Fact]
    public void A_failure_seen_by_the_action_wrapper_and_the_global_handler_counts_once()
    {
        var budget = new UiFailureBudget(new TestClock());
        var shared = new InvalidOperationException();
        budget.Handle(shared);
        budget.Handle(shared);
        budget.Handle(new InvalidOperationException());
        Assert.Equal(UiFailureResponse.Continue, budget.Handle(new InvalidOperationException()));
    }

    [Theory]
    [InlineData(typeof(OutOfMemoryException))]
    [InlineData(typeof(StackOverflowException))]
    [InlineData(typeof(AccessViolationException))]
    public void Corrupting_failures_are_never_continued(Type type)
    {
        var budget = new UiFailureBudget(new TestClock());
        var error = (Exception)Activator.CreateInstance(type)!;
        Assert.Equal(UiFailureResponse.Terminate, budget.Handle(error));
    }

    sealed class TestClock : TimeProvider
    {
        public long Timestamp { get; set; }
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Timestamp;
    }
}
