namespace PgmStudio.Geom.Tests;

/// <summary>A run holds its first block and not its max, shares blocks with an overlapping run, and reads a gap as a
/// negative share.</summary>
public sealed class SpanTests
{
    [Test]
    public async Task A_run_holds_min_to_one_before_max()
    {
        var run = new Span(3, 6);
        await Assert.That(run.Contains(3)).IsTrue();
        await Assert.That(run.Contains(5)).IsTrue();
        await Assert.That(run.Contains(6)).IsFalse();
        await Assert.That(run.Length).IsEqualTo(3);
        await Assert.That(run.Last).IsEqualTo(5);
        await Assert.That(Span.FromLast(3, 5)).IsEqualTo(run);
        await Assert.That(new Span(4, 4).IsEmpty).IsTrue();
    }

    [Test]
    public async Task A_run_between_two_lines_holds_the_blocks_whose_centres_lie_between_them()
    {
        await Assert.That(Span.Between(3, 6)).IsEqualTo(new Span(3, 6));
        await Assert.That(Span.Between(6, 3)).IsEqualTo(new Span(3, 6));
        await Assert.That(Span.Between(3.4, 6.6)).IsEqualTo(new Span(3, 7));
        await Assert.That(Span.Between(3.6, 6.5)).IsEqualTo(new Span(4, 6)).Because("a centre on the lower line counts and one on the higher does not");
        await Assert.That(Span.Between(4, 4).IsEmpty).IsTrue();
    }

    [Test]
    [Arguments(3.0, 6.0)]
    [Arguments(3.5, 6.0)]
    [Arguments(3.0, 6.5)]
    [Arguments(3.4, 6.6)]
    public async Task A_run_between_two_lines_holds_the_blocks_an_outline_with_those_edges_covers(double low, double high)
    {
        var covered = Shape.Inside([[low, low], [high, low], [high, high], [low, high]]).ToList();
        await Assert.That(covered.Select(cell => cell.X).Distinct()).IsEquivalentTo(Enumerable.Range(Span.Between(low, high).Min, Span.Between(low, high).Length));
        await Assert.That(covered.Select(cell => cell.Z).Distinct()).IsEquivalentTo(Enumerable.Range(Span.Between(low, high).Min, Span.Between(low, high).Length));
    }

    [Test]
    public async Task Two_runs_share_their_overlap_touch_at_zero_and_read_a_gap_negative()
    {
        await Assert.That(new Span(0, 10).Shared(new Span(7, 12))).IsEqualTo(3);
        await Assert.That(new Span(0, 10).Shared(new Span(10, 12))).IsEqualTo(0);
        await Assert.That(new Span(0, 10).Shared(new Span(13, 15))).IsEqualTo(-3);
        await Assert.That(new Span(0, 10).Around(new Span(13, 15))).IsEqualTo(new Span(0, 15));
    }

    [Test]
    public async Task Multiples_start_at_the_first_one_inside_and_stop_before_the_end()
    {
        await Assert.That(new Span(-9, 8).Multiples(4)).IsEquivalentTo([-8, -4, 0, 4]);
        await Assert.That(new Span(-9, 8).Offset(-8)).IsEqualTo(1);
    }

    [Test]
    public async Task Merged_joins_runs_that_touch_or_overlap_in_order()
    {
        await Assert.That(Span.Merged([new(8, 10), new(0, 3), new(3, 5), new(4, 7)])).IsEquivalentTo(new Span[] { new(0, 7), new(8, 10) });
        await Assert.That(Span.Merged([])).IsEmpty();
    }

    [Test]
    public async Task Blocks_stand_in_the_runs_nothing_breaks() =>
        await Assert.That(Span.Runs([4, -1, 0, 5, 9])).IsEquivalentTo([new Span(-1, 1), new Span(4, 6), new Span(9, 10)], TUnit.Assertions.Enums.CollectionOrdering.Matching);

    [Test]
    [Arguments(5, 5)]
    [Arguments(-3, 2)]
    [Arguments(11, 8)]
    public async Task A_stretch_starts_as_near_as_it_fits(int from, int start)
        => await Assert.That(new Span(2, 11).Nearest(from, 3)).IsEqualTo(start);

    [Test]
    public async Task A_stretch_longer_than_the_span_ends_where_it_ends()
        => await Assert.That(new Span(2, 5).Nearest(3, 7)).IsEqualTo(-2);
}
