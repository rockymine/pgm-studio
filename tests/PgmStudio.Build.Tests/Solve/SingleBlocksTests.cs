using PgmStudio.Geom;
using PgmStudio.Build.Solve;

namespace PgmStudio.Build.Tests.Solve;

/// <summary>Single blocks: the columns that stand over or under three or more of their four neighbours.</summary>
public sealed class SingleBlocksTests
{
    private static Dictionary<Column, int> Level(params (Column Cell, int Top)[] set)
    {
        var tops = new ColumnRect(0, 0, 9, 9).Cells().ToDictionary(cell => cell, _ => 10);
        foreach (var (cell, top) in set) tops[cell] = top;
        return tops;
    }

    [Test]
    public async Task A_column_over_or_under_every_neighbour_stands_alone()
    {
        var found = SingleBlocks.Of(Level(((2, 2), 7), ((6, 6), 13))).ToDictionary(block => block.Cell);
        await Assert.That(found.Keys).IsEquivalentTo(new Column[] { (2, 2), (6, 6) });
        await Assert.That(found.Values.All(block => block.Alone && block.Nearest == 10)).IsTrue();
        await Assert.That(found[(2, 2)].Raised).IsFalse();
        await Assert.That(found[(6, 6)].Raised).IsTrue();
    }

    [Test]
    public async Task The_nearest_height_is_the_closest_of_the_three_it_stands_out_from()
    {
        var spur = SingleBlocks.Of(Level(((4, 4), 13), ((4, 3), 13), ((5, 4), 12), ((3, 4), 11))).Single(block => block.Cell == (4, 4));
        await Assert.That(spur.Alone).IsFalse();
        await Assert.That(spur.Nearest).IsEqualTo(12);
    }

    [Test]
    public async Task A_column_on_the_outline_is_judged_by_three_neighbours_and_a_corner_never()
    {
        var found = SingleBlocks.Of(Level(((0, 4), 15), ((0, 0), 15))).Single();
        await Assert.That(found.Cell).IsEqualTo((Column)(0, 4));
        await Assert.That(found.Alone).IsFalse();
    }
}
