namespace PgmStudio.Geom.Tests;

/// <summary>Block edges joined corner to corner.</summary>
public sealed class BlockEdgeTests
{
    private static List<BlockEdge> Round(params ColumnRect[] rects)
    {
        var land = Columns.Of(rects);
        return [.. BlockEdge.Leaving(land, land.Contains)];
    }

    [Test]
    public async Task The_edges_round_one_shape_are_one_chain_in_the_order_given()
    {
        var edges = Round(new ColumnRect(0, 0, 4, 2), new ColumnRect(0, 2, 2, 5));

        var chain = BlockEdge.Chains(edges).Single();

        await Assert.That(chain.SequenceEqual(edges)).IsTrue();
    }

    [Test]
    public async Task Shapes_apart_are_chains_of_their_own_and_a_shared_corner_joins_them()
    {
        var apart = BlockEdge.Chains(Round(new ColumnRect(5, 0, 7, 2), new ColumnRect(0, 0, 2, 2)));
        await Assert.That(apart.Select(chain => chain.Count)).IsEquivalentTo([8, 8]);

        await Assert.That(BlockEdge.Chains(Round(new ColumnRect(0, 0, 2, 2), new ColumnRect(2, 2, 4, 4))).Single().Count).IsEqualTo(16);
    }

    [Test]
    public async Task Chains_met_late_by_one_edge_are_joined()
    {
        BlockEdge Under(int x) => new(new Column(x, 0), new Column(x, 1));

        await Assert.That(BlockEdge.Chains([Under(0), Under(2), Under(1)]).Single().Select(edge => edge.Inside.X)).IsEquivalentTo([0, 2, 1]);
        await Assert.That(BlockEdge.Chains([Under(3), Under(0)]).Select(chain => chain[0].Inside.X).First()).IsEqualTo(3);
        await Assert.That(BlockEdge.Chains([])).IsEmpty();
    }
}
