using PgmStudio.Build.Solve;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Solve;

/// <summary>Straight edges: the steps of a ground that keep one line along an axis.</summary>
public sealed class StraightEdgesTests
{
    // a terrace of 10 columns along x over ground that falls away further beside its second half
    private static Dictionary<Column, int> Terrace() =>
        new ColumnRect(0, 0, 14, 8).Cells().ToDictionary(cell => cell, cell => cell switch
        {
            { Z: < 4, X: >= 2 and < 12 } => 12,
            { X: < 7 } => 11,
            _ => 10,
        });

    [Test]
    public async Task An_edge_runs_as_long_as_the_height_over_it_holds()
    {
        var edge = StraightEdges.InOrder(Terrace(), shortest: 8).Single();
        await Assert.That(edge.Down).IsEqualTo(Side.South);
        await Assert.That(edge.Heads).IsEquivalentTo(Enumerable.Range(2, 10).Select(x => new Column(x, 3)));
    }

    [Test]
    public async Task The_fall_asked_for_ends_an_edge_where_the_ground_falls_further()
    {
        var edges = StraightEdges.InOrder(Terrace(), shortest: 5, rise: 1).ToList();
        await Assert.That(edges.Single().Heads).IsEquivalentTo(Enumerable.Range(2, 5).Select(x => new Column(x, 3)));
        await Assert.That(StraightEdges.InOrder(Terrace(), shortest: 6, rise: 1)).IsEmpty();
    }

    [Test]
    public async Task Edges_come_side_by_side_and_then_in_the_order_of_the_columns()
    {
        var tops = new ColumnRect(0, 0, 9, 9).Cells().ToDictionary(cell => cell, cell => 20 - cell.X);
        var forward = StraightEdges.InOrder(tops, shortest: 8).ToList();
        var backward = StraightEdges.InOrder(new Dictionary<Column, int>(tops.Reverse()), shortest: 8).ToList();
        await Assert.That(forward.Count).IsEqualTo(8);
        await Assert.That(forward.Select(edge => edge.Heads[0].X).SequenceEqual(Enumerable.Range(0, 8))).IsTrue();
        await Assert.That(backward.Select(edge => edge.Heads[0].X).SequenceEqual(Enumerable.Range(0, 8).Reverse())).IsTrue();

        var ridge = tops.Keys.ToDictionary(cell => cell, cell => cell.X == 4 ? 11 : 10);
        await Assert.That(StraightEdges.InOrder(ridge, shortest: 8).Select(edge => edge.Down).SequenceEqual([Side.East, Side.West])).IsTrue();
    }
}
