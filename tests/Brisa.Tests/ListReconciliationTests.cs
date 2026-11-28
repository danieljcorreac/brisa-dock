using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class ListReconciliationTests
{
    [Theory]
    [InlineData("", "")]
    [InlineData("ABC", "ABC")]
    [InlineData("", "ABC")]
    [InlineData("ABC", "")]
    [InlineData("ABC", "ABCD")]
    [InlineData("ABC", "DABC")]
    [InlineData("ABCD", "ABD")]
    [InlineData("ABCD", "BCDA")]
    [InlineData("ABCD", "DABC")]
    [InlineData("ABCD", "DCBA")]
    [InlineData("ABCDE", "AXCEBY")]
    public void Applying_the_plan_produces_the_new_order(string current, string next)
    {
        var plan = ListReconciliation.Plan(current.ToArray(), next.ToArray());
        var list = current.ToList();
        ListReconciliation.Apply(list, plan);
        Assert.Equal(next, new string(list.ToArray()));
    }

    [Fact]
    public void An_unchanged_list_needs_no_edits()
    {
        var plan = ListReconciliation.Plan("ABC".ToArray(), "ABC".ToArray());
        Assert.True(plan.IsEmpty);
        Assert.Equal("ABC", new string(plan.Unchanged.ToArray()));
    }

    [Fact]
    public void Moving_one_row_to_the_end_keeps_the_others_mounted()
    {
        var plan = ListReconciliation.Plan("ABCD".ToArray(), "BCDA".ToArray());
        Assert.Equal(['A'], plan.Moved);
        Assert.Equal("BCD", new string(plan.Unchanged.ToArray()));
        Assert.Equal([(3, 'A')], plan.Placements);
        Assert.Empty(plan.Removed);
        Assert.Empty(plan.Inserted);
    }

    [Fact]
    public void Removed_and_inserted_rows_are_reported_separately_from_kept_rows()
    {
        var plan = ListReconciliation.Plan("ABCD".ToArray(), "AXCD".ToArray());
        Assert.Equal(['B'], plan.Removed);
        Assert.Equal(['X'], plan.Inserted);
        Assert.Empty(plan.Moved);
        Assert.Equal("ACD", new string(plan.Unchanged.ToArray()));
        Assert.Equal([(1, 'X')], plan.Placements);
    }

    [Fact]
    public void Reversing_keeps_one_row_mounted()
    {
        var plan = ListReconciliation.Plan("ABCD".ToArray(), "DCBA".ToArray());
        Assert.Single(plan.Unchanged);
        Assert.Equal(3, plan.Moved.Count);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Random_reorders_round_trip_and_keep_a_longest_ordered_run(int seed)
    {
        var random = new Random(seed);
        var current = Enumerable.Range(0, 40).Where(_ => random.Next(4) > 0).ToArray();
        var next = current
            .Where(_ => random.Next(5) > 0)
            .Concat(Enumerable.Range(100, random.Next(6)))
            .OrderBy(_ => random.Next())
            .ToArray();
        var plan = ListReconciliation.Plan(current, next);
        var list = current.ToList();
        ListReconciliation.Apply(list, plan);
        Assert.Equal(next, list);
        Assert.Equal(current.Intersect(next).Count(), plan.Unchanged.Count + plan.Moved.Count);
        var order = plan.Unchanged.Select(key => Array.IndexOf(next, key)).ToArray();
        Assert.Equal(order.Order(), order);
    }

    [Fact]
    public void Duplicate_keys_are_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            ListReconciliation.Plan("ABA".ToArray(), "AB".ToArray())
        );
        Assert.Throws<ArgumentException>(() =>
            ListReconciliation.Plan("AB".ToArray(), "ABB".ToArray())
        );
    }

    [Fact]
    public void Task_row_keys_separate_repeated_ids()
    {
        TodoItem[] visible = [new("a", "uno"), new("b", "dos"), new("a", "copia")];
        Assert.Equal([("a", 0), ("b", 0), ("a", 1)], TaskRows.Keys(visible));
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void Task_rows_update_in_place_unless_archiving_changes(
        bool shownArchived,
        bool nextArchived,
        bool expected
    )
    {
        var shown = new TodoItem("a", "texto", Archived: shownArchived);
        var next = shown with { Text = "otro", Done = true, Archived = nextArchived };
        Assert.Equal(expected, TaskRows.UpdatesInPlace(shown, next));
    }

    [Fact]
    public void Task_rows_with_another_id_are_not_reused()
    {
        Assert.False(TaskRows.UpdatesInPlace(new("a", "x"), new("b", "x")));
    }
}
