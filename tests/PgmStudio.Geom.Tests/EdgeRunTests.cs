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
}
