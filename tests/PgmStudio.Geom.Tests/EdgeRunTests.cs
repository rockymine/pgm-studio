namespace PgmStudio.Geom.Tests;

public sealed class EdgeRunTests
{
    [Test]
    public async Task The_edges_round_a_rectangle_join_into_its_four_sides()
    {
        var room = Columns.Of(new ColumnRect(2, 3, 6, 5));
        var runs = EdgeRun.Of(BlockEdge.Leaving(room, room.Contains)).Select(run => (run.FromX, run.FromZ, run.ToX, run.ToZ, run.Inward));

        await Assert.That(runs).IsEquivalentTo([(2, 3, 2, 5, 1), (6, 3, 6, 5, -1), (2, 3, 6, 3, 1), (2, 5, 6, 5, -1)]);
    }

    [Test]
    public async Task The_inner_row_of_a_run_is_the_row_of_blocks_the_edges_leave()
    {
        var room = Columns.Of(new ColumnRect(2, 3, 6, 5));
        var rows = EdgeRun.Of(BlockEdge.Leaving(room, room.Contains)).Select(run => run.Inside);

        await Assert.That(rows).IsEquivalentTo([new ColumnRect(2, 3, 3, 5), new ColumnRect(5, 3, 6, 5), new ColumnRect(2, 3, 6, 4), new ColumnRect(2, 4, 6, 5)]);
    }

    [Test]
    public async Task Every_run_round_a_box_names_the_side_it_lies_on()
    {
        var room = Columns.Of(new ColumnRect(2, 3, 6, 5));
        var sides = EdgeRun.Of(BlockEdge.Leaving(room, room.Contains)).Select(run => (run.Side, run.Inside));

        await Assert.That(sides).IsEquivalentTo(new[]
        {
            (Side.West, new ColumnRect(2, 3, 3, 5)), (Side.East, new ColumnRect(5, 3, 6, 5)),
            (Side.North, new ColumnRect(2, 3, 6, 4)), (Side.South, new ColumnRect(2, 4, 6, 5)),
        });
    }
}
