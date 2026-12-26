using PgmStudio.Geom;

namespace PgmStudio.Measures.Tests;

/// <summary>The void a build zone stops short of a coast by.</summary>
public sealed class ZoneGapTests
{
    private static Columns Rect(int minX, int minZ, int lastX, int lastZ) => Columns.Of(ColumnRect.FromLast(minX, minZ, lastX, lastZ));

    private static IReadOnlyList<(ColumnRect Box, int Width)> Gaps(Columns land, Columns zone) =>
        [.. ZoneGap.Of(land, zone).Select(gap => (gap.Patch.Bounds, gap.Width))];

    [Test]
    [Arguments(9, true)]
    [Arguments(10, false)]
    public async Task A_zone_within_ten_blocks_of_a_coast_leaves_a_gap_as_wide_as_the_void(int wide, bool found) =>
        await Assert.That(Gaps(Rect(0, 0, 4, 19), Rect(5 + wide, 0, 30, 19)))
            .IsEquivalentTo(found ? [(ColumnRect.FromLast(5, 0, 4 + wide, 19), wide)] : Array.Empty<(ColumnRect, int)>());

    [Test]
    public async Task A_strip_between_two_coasts_is_as_wide_as_it_is_thick()
    {
        var strip = Rect(4, 5, 9, 5);

        await Assert.That(Gaps(Rect(0, 0, 9, 9).Except(strip), Rect(10, 0, 19, 9))).IsEquivalentTo([(strip.Bounds, 1)]);
    }

    [Test]
    [Arguments(7, 5, false)]
    [Arguments(7, 4, true)]
    [Arguments(8, 8, false)]
    public async Task A_hole_that_reads_as_a_bay_is_no_gap(int wide, int deep, bool found)
    {
        var hole = Rect(5, 5, 4 + wide, 4 + deep);
        var land = Rect(0, 0, 9 + wide, 9 + deep).Except(hole).Except(Rect(0, 5 + deep, 9 + wide, 9 + deep));
        var zone = Rect(0, 5 + deep, 9 + wide, 9 + deep);

        await Assert.That(ZoneGap.Of(land, zone).Count).IsEqualTo(found ? 1 : 0);
    }

    [Test]
    public async Task A_ragged_hole_is_a_gap_where_a_rectangle_as_large_is_a_bay()
    {
        var rectangle = Rect(5, 5, 11, 9);
        var ragged = rectangle.Except(Columns.Of(new Column[] { new(5, 5), new(6, 5), new(10, 5), new(11, 5) }));

        await Assert.That(ZoneGap.Of(Rect(0, 0, 16, 9).Except(rectangle), Rect(0, 10, 16, 14))).IsEmpty();
        await Assert.That(Gaps(Rect(0, 0, 16, 9).Except(ragged), Rect(0, 10, 16, 14))).IsEquivalentTo([(rectangle.Bounds, 5)]);
    }

    [Test]
    public async Task Gaps_come_largest_first_and_land_between_hides_the_zone()
    {
        var land = Rect(0, 0, 4, 19).Union(Rect(7, 0, 8, 7)).Union(Rect(17, 0, 20, 19));
        var zone = Rect(9, 0, 14, 19);

        await Assert.That(Gaps(land, zone)).IsEquivalentTo(
            [(ColumnRect.FromLast(5, 8, 8, 19), 4), (ColumnRect.FromLast(15, 0, 16, 19), 2)], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }
}
