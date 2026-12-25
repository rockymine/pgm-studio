using PgmStudio.Build.Solve;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Solve;

/// <summary>The staircase along the board's edge broken up: at every riser where the outline and its inner column
/// climb together, the upper step's first row gives way, in the inner column or in both over a few rows.</summary>
public sealed class EdgeStripsTests
{
    private static Dictionary<Column, int> Ground(int width, int depth, Func<int, int, int> top)
    {
        var surface = new Dictionary<Column, int>();
        for (var x = 0; x < width; x++)
            for (var z = 0; z < depth; z++)
                surface[(x, z)] = top(x, z);
        return surface;
    }

    // The board's edge at x 0: the outer two columns level, climbing a block every five rows along the edge, over
    // ground a block lower inside; the far edge at x 9 climbs the same way.
    private static Dictionary<Column, int> Stepped() => Ground(10, 40, (x, z) => 20 + z / 5 - (x <= 1 ? 0 : 1));

    [Test]
    public async Task Every_riser_has_the_first_row_up_give_way_in_its_inner_column()
    {
        var tops = Stepped();
        var moved = EdgeShift.OfEdgeStrips(tops, _ => true);
        var near = moved.Where(entry => entry.Key.X <= 4 && entry.Key.Z is >= 2 and <= 37).ToDictionary(entry => entry.Key, entry => entry.Value);

        await Assert.That(moved.All(entry => entry.Value == tops[entry.Key] - 1)).IsTrue();
        await Assert.That(near.Keys.All(cell => cell.X <= 1)).IsTrue();
        // the riser at the start of each step: its first row's inner column drops, or both over its first rows
        for (var step = 1; step < 8; step++)
            await Assert.That(moved.ContainsKey((1, step * 5))).IsTrue();
        // the rest of each step stays: never a whole step of five dropped in both columns
        for (var step = 1; step < 8; step++)
            await Assert.That(Enumerable.Range(step * 5, 5).All(z => moved.ContainsKey((0, z)))).IsFalse();
    }

    [Test]
    public async Task An_edge_whose_columns_differ_or_lie_flat_is_left()
    {
        await Assert.That(EdgeShift.OfEdgeStrips(Ground(10, 40, (x, z) => 20), _ => true)).IsEmpty();
        await Assert.That(EdgeShift.OfEdgeStrips(Ground(10, 40, (x, z) => 30 - x + z / 5), _ => true)).IsEmpty();
    }

    [Test]
    public async Task A_column_that_may_not_move_keeps_its_top()
    {
        var moved = EdgeShift.OfEdgeStrips(Stepped(), cell => cell.X != 1);
        await Assert.That(moved.Keys.Any(cell => cell.X == 1)).IsFalse();
    }

    [Test]
    public async Task A_riser_is_named_by_its_first_columns_the_way_it_climbs_and_its_rows()
    {
        var riser = EdgeStrips.Of(Ground(10, 12, (x, z) => x <= 1 && z >= 6 ? 12 : 10)).Single(strip => strip.Inward == Side.East);
        await Assert.That(riser).IsEqualTo(new EdgeStrip((0, 6), Side.East, Side.South, 6));
        await Assert.That(riser.Inner(2)).IsEqualTo((Column)(1, 8));
    }

    [Test]
    public async Task A_riser_of_one_block_under_a_step_of_one_row_is_a_slope()
    {
        await Assert.That(EdgeStrips.Of(Ground(10, 12, (_, z) => 10 + z)).Where(strip => strip.Rows == 1)).IsEmpty();
        await Assert.That(EdgeStrips.Of(Ground(10, 12, (_, z) => 10 + 2 * z)).Where(strip => strip.Rows == 1)).IsNotEmpty();
    }
}
