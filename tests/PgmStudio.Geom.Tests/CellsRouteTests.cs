using PgmStudio.Geom;

namespace PgmStudio.Geom.Tests;

/// <summary>
/// The topology reads over a cell set: the ways round a hole and the ray a cut is made with. Every case is a
/// shape whose answer is known by construction, because the thing being tested is whether a measurement
/// distinguishes two boards a reachability check cannot — a ring and a ring with one arm cut are both
/// "connected", and only these say which is which.
/// </summary>
public sealed class CellsRouteTests
{
    private static Columns Grid(params string[] rows) =>
        Columns.Where(ColumnRect.FromSize(0, 0, rows.Max(row => row.Length), rows.Length),
            column => column.X < rows[column.Z].Length && rows[column.Z][column.X] == '#');

    // A ring: two arms of equal length round a hole three cells wide.
    private static Columns Ring() => Grid(
        "#########",
        "#########",
        "###   ###",
        "###   ###",
        "###   ###",
        "#########",
        "#########");

    private static Columns Hole(Columns within) => within.Filled().Except(within);

    [Test]
    public async Task WaysRound_reports_two_when_a_journey_may_pass_either_side()
    {
        var ring = Ring();
        await Assert.That(Cells.WaysRound((0, 3), (8, 3), Hole(ring), ring, horizontal: false)).IsEqualTo(2);
    }

    [Test]
    public async Task WaysRound_reports_one_when_the_hole_stands_but_an_arm_is_severed()
    {
        // The notch at x 2 sits OUTSIDE the ring, so the hole is untouched and only the north arm is walkable.
        // Cutting the arm itself is not this test: removing it opens the hole, and a ring without an arm is a
        // cup with nothing to go round.
        var severed = Grid(
            "#########",
            "#########",
            "###   ###",
            "###   ###",
            "###   ###",
            "## ######",
            "## ######");

        await Assert.That(Hole(severed).Count).IsEqualTo(9).Because("the hole is still enclosed");
        await Assert.That(Cells.WaysRound((0, 3), (8, 3), Hole(severed), severed, horizontal: false)).IsEqualTo(1);
    }

    [Test]
    public async Task An_open_bay_is_not_a_hole_and_has_no_way_round()
    {
        var cup = Grid(
            "#########",
            "#########",
            "###   ###",
            "###   ###",
            "###   ###",
            "###   ###");

        await Assert.That(Hole(cup).IsEmpty).IsTrue();
        await Assert.That(Cells.WaysRound((0, 3), (8, 3), Hole(cup), cup)).IsEqualTo(0);
    }

    [Test]
    public async Task RayCut_runs_from_the_hole_to_the_bound_on_the_side_asked_for()
    {
        var ring = Ring();
        var bounds = ring.Bounds;
        var hole = Hole(ring);

        // Vertical rays leave the hole's median column and reach the board's edge, one each way.
        var north = Cells.RayCut(hole, bounds, horizontal: false, forward: false);
        var south = Cells.RayCut(hole, bounds, horizontal: false, forward: true);

        await Assert.That(north).IsEqualTo(Columns.Of([(4, 1), (4, 0)]));
        await Assert.That(south).IsEqualTo(Columns.Of([(4, 5), (4, 6)]));
        await Assert.That(north.Overlaps(south)).IsFalse().Because("the two rays are opposite halves of one line");
    }
}
