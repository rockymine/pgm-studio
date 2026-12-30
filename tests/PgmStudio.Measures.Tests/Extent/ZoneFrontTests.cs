
using PgmStudio.Geom;

namespace PgmStudio.Measures.Tests;

/// <summary>The front between two coasts, read off a grid.</summary>
public sealed class ZoneFrontTests
{
    private static ZoneFront Front((double X, double Z) towards, Func<Column, bool> strait)
    {
        var frame = ColumnRect.FromLast(-30, -30, 30, 30);
        var gap = Columns.Where(frame, strait);
        return ZoneFront.Read(Columns.Of(frame).Except(gap), gap, [(-towards.X, -towards.Z)], [towards])!;
    }

    [Test]
    public async Task A_side_faces_the_front_when_it_looks_from_team_to_team()
    {
        var eastToWest = Front((20, 0), column => Math.Abs(column.X) <= 8);
        var northToSouth = Front((0, 20), column => Math.Abs(column.Z) <= 8);
        var slanted = Front((20, 20), column => Math.Abs(column.X + column.Z) <= 10);

        await Assert.That((eastToWest.Axis, northToSouth.Axis, slanted.Axis)).IsEqualTo(("z", "x", "slant"));
        await Assert.That(Sides.All.Where(eastToWest.Faces)).IsEquivalentTo([Side.West, Side.East]);
        await Assert.That(Sides.All.Where(northToSouth.Faces)).IsEquivalentTo([Side.North, Side.South]);
        await Assert.That(Sides.All.Where(slanted.Faces)).IsEquivalentTo(Sides.All);
    }

    [Test]
    [Arguments(10, 0, "z")]
    [Arguments(0, 10, "x")]
    public async Task The_front_the_zone_and_the_open_rows_are_counted_across_the_line_between_the_teams(int x, int z, string axis)
    {
        var strait = Columns.Where(ColumnRect.FromLast(-30, -30, 30, 30), column => Math.Abs(axis == "z" ? column.X : column.Z) <= 8);
        var zone = Columns.Where(strait.Bounds, column => strait.Contains(column) && (axis == "z" ? column.Z : column.X) is >= -30 and < 0);
        var front = ZoneFront.Read(Columns.Of(ColumnRect.FromLast(-30, -30, 30, 30)).Except(strait), zone, [(-x, -z)], [(x, z)])!;

        await Assert.That((front.Axis, front.Front, front.Zone, front.Pieces)).IsEqualTo((axis, new Span(-30, 31), new Span(-30, 0), 1));
        await Assert.That(front.Crossings).IsEquivalentTo([new OpenCrossing(new Span(0, 31), 17)]);
        await Assert.That((front.Share, front.Ends)).IsEqualTo((30 / 61.0, new Alignment(0, 31)));
    }

    private static Columns Rect(int minX, int minZ, int lastX, int lastZ) => Columns.Of(ColumnRect.FromLast(minX, minZ, lastX, lastZ));

    private static ZoneFront? Across(Columns land, Columns zone) => ZoneFront.Read(land, zone, [(-10, 0)], [(10, 0)]);

    [Test]
    [Arguments(10, true)]
    [Arguments(9, false)]
    public async Task A_stone_inside_the_zone_is_passed_and_is_an_island_from_ten_rows(int rows, bool island)
    {
        var (strait, stone) = (Rect(-8, -30, 8, 30), Rect(3, 0, 6, rows - 1));
        var front = Across(Rect(-30, -30, 30, 30).Except(strait).Union(stone), strait.Except(stone))!;

        await Assert.That((front.Front, front.LowHalf, front.HighHalf)).IsEqualTo((new Span(-30, 31), new Span(-30, 31), new Span(-30, 31)));
        await Assert.That(front.Island).IsEqualTo(island ? new Span(0, rows) : null);
    }

    [Test]
    public async Task An_island_between_two_shores_is_passed_where_no_zone_stands()
    {
        var land = Rect(-30, -30, 30, 30).Except(Rect(-8, -30, 8, 30)).Union(Rect(-2, 0, 2, 11));
        var front = Across(land, Columns.Empty)!;

        await Assert.That((front.Front, front.Island)).IsEqualTo((new Span(-30, 31), (Span?)new Span(0, 12)));
        await Assert.That(front.Crossings).IsEquivalentTo([new OpenCrossing(new Span(-30, 31), 17)]);
    }

    [Test]
    [Arguments(3, 31, 31)]
    [Arguments(4, 31, 10)]
    [Arguments(6, 31, 10)]
    [Arguments(7, 10, 10)]
    public async Task A_recess_ends_the_front_past_six_blocks_and_its_own_half_past_three(int deep, int frontEnd, int halfEnd)
    {
        var strait = Rect(-8, -30, 8, 30).Union(Rect(9, 10, 8 + deep, 30));
        var front = Across(Rect(-40, -30, 40, 30).Except(strait), Rect(-8, -30, 8, 9))!;

        await Assert.That(front.Front).IsEqualTo(new Span(-30, frontEnd));
        await Assert.That((front.LowHalf, front.HighHalf)).IsEqualTo((new Span(-30, 31), new Span(-30, halfEnd)));
    }

    [Test]
    [Arguments(9, 1.0)]
    [Arguments(8, 30 / 61.0)]
    public async Task A_row_is_crossed_where_the_zone_spans_half_its_gap(int wide, double crossed)
    {
        var strait = Rect(-8, -30, 8, 30);
        var front = Across(Rect(-30, -30, 30, 30).Except(strait), Rect(-8, -30, 8, -1).Union(Rect(-8, 0, wide - 9, 30)))!;

        await Assert.That(front.Crossed).IsEqualTo(crossed);
        await Assert.That(front.Crossings).IsEquivalentTo(crossed == 1 ? Array.Empty<OpenCrossing>() : [new OpenCrossing(new Span(0, 31), 17)]);
    }

    [Test]
    [Arguments(30, true)]
    [Arguments(31, false)]
    public async Task A_zone_more_than_thirty_blocks_off_the_centre_is_no_middle_zone(int away, bool found) =>
        await Assert.That(Across(Rect(-50, -10, 50, 10).Except(Rect(-35, -10, 35, 10)), Rect(away, -10, 35, 10)) is not null).IsEqualTo(found);

    [Test]
    public async Task Diagonal_teams_whose_middle_lies_off_the_map_have_no_front()
    {
        var land = Rect(30, 30, 40, 40);

        await Assert.That(ZoneFront.Read(land, Columns.Empty, [(0, 0)], [(20, 20)])).IsNull();
        await Assert.That(ZoneFront.Read(land, land, [(0, 0)], [(20, 20)])).IsNull();
    }

    [Test]
    public async Task Two_teams_in_one_place_have_no_front() =>
        await Assert.That(ZoneFront.Read(Columns.Of(ColumnRect.FromLast(0, 0, 9, 9)), Columns.Empty, [(4, 4)], [(4, 4)])).IsNull();
}
