using PgmStudio.Geom;

namespace PgmStudio.Geom.Tests;

/// <summary>The straight lines across a column set and the shortest walk through one.</summary>
public sealed class StraightCutTests
{
    private static Columns Rect(int minX, int minZ, int width, int depth) => Columns.Of(ColumnRect.FromSize(minX, minZ, width, depth));

    [Test]
    public async Task The_shortest_cut_through_a_strip_is_as_long_as_the_strip_is_wide()
    {
        var strip = Rect(0, 0, 40, 10);
        foreach (var column in new Column[] { (20, 0), (20, 4), (20, 9) })
        {
            var cut = StraightCut.Through(column, strip, 40).First();
            await Assert.That(cut.Length).IsEqualTo(10).Within(1e-6);
            await Assert.That(cut.Columns).IsEqualTo(Rect(20, 0, 1, 10));
            await Assert.That(new[] { cut.From, cut.To }).IsEquivalentTo(new Column[] { (20, -1), (20, 10) });
        }
    }

    [Test]
    public async Task A_cut_across_a_slanted_strip_runs_across_it_and_not_along_the_axes()
    {
        // a band at 45 degrees, 10 blocks wide across
        var band = Columns.Where(new ColumnRect(0, 0, 60, 60), column => Math.Abs(column.X - column.Z) <= 7);
        var cut = StraightCut.Through(new Column(30, 30), band, 40).First();
        await Assert.That(cut.Length).IsBetween(9, 12);
        await Assert.That(band.WidthAt(new Column(30, 30))).IsEqualTo(15);
    }

    [Test]
    public async Task No_edge_step_passes_a_cut_in_any_direction()
    {
        var land = Rect(0, 0, 21, 21);
        var cuts = StraightCut.Through(new Column(10, 10), land, 40).ToList();
        await Assert.That(cuts.Count).IsEqualTo(StraightCut.Directions);
        foreach (var cut in cuts)
            await Assert.That(land.Except(cut.Columns).Components().Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_cut_longer_than_asked_or_through_no_held_column_is_not_answered()
    {
        await Assert.That(StraightCut.Through(new Column(5, 5), Rect(0, 0, 11, 11), 10)).IsEmpty();
        await Assert.That(StraightCut.Through(new Column(50, 5), Rect(0, 0, 11, 11), 40)).IsEmpty();
    }

    [Test]
    public async Task The_shortest_way_goes_round_a_gap_and_cuts_no_corner()
    {
        var land = Rect(0, 0, 7, 5).Except(Rect(3, 0, 1, 4));
        var way = Cells.ShortestWay(Columns.Of([new Column(0, 0)]), Columns.Of([new Column(6, 0)]), land);

        await Assert.That(way[0]).IsEqualTo(new Column(0, 0));
        await Assert.That(way[^1]).IsEqualTo(new Column(6, 0));
        await Assert.That(way).Contains(new Column(2, 4)).And.Contains(new Column(3, 4)).And.Contains(new Column(4, 4));
        await Assert.That(Cells.ShortestWay(Columns.Of([new Column(0, 0)]), Columns.Of([new Column(6, 0)]), land.Except(Rect(3, 4, 1, 1)))).IsEmpty();
    }

    [Test]
    public async Task A_slanted_cut_gives_way_to_the_shortest_one_along_an_axis_nearby_that_holds_and_is_little_longer()
    {
        var land = Rect(0, 0, 40, 10).Union(Rect(40, 0, 20, 30));
        var slanted = StraightCut.Through(new Column(39, 5), land, 12).First(cut => cut.Columns.Bounds.Width > 1);
        await Assert.That(slanted.Squared(land, _ => true).Columns.Bounds.Width).IsEqualTo(1);
        await Assert.That(slanted.Squared(land, _ => true).Length).IsEqualTo(10).Within(1e-6);
        await Assert.That(slanted.Squared(land, _ => false)).IsEqualTo(slanted);
        await Assert.That(slanted.Squared(land, cut => cut.Columns.Bounds.MinX == 38).Columns).IsEqualTo(Rect(38, 0, 1, 10));
    }

    [Test]
    public async Task Land_reaches_as_far_along_a_cut_as_its_blocks_lie_apart_in_its_direction()
    {
        var cut = StraightCut.Through(new Column(5, 5), Rect(0, 0, 40, 10), 40).First();
        await Assert.That(cut.Along(Rect(100, -10, 3, 30))).IsEqualTo(30).Within(1e-6);
    }
}
