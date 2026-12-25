using PgmStudio.Build.Solve;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Build.Tests.Solve;

/// <summary>Right angles rounded: a square corner of a height line is cut or filled a block at the corner and along
/// the start of each edge.</summary>
public sealed class RightAnglesTests
{
    private static Dictionary<Column, int> Ground(int width, int depth, Func<int, int, int> top)
    {
        var surface = new Dictionary<Column, int>();
        for (var x = 0; x < width; x++)
            for (var z = 0; z < depth; z++)
                surface[(x, z)] = top(x, z);
        return surface;
    }

    private static bool Inside(int x, int z, int minX, int minZ, int maxX, int maxZ)
        => x >= minX && x <= maxX && z >= minZ && z <= maxZ;

    [Test]
    public async Task Each_corner_of_a_raised_square_is_cut_a_block_at_the_corner_and_along_both_edges()
    {
        var tops = Ground(12, 12, (x, z) => Inside(x, z, 3, 3, 8, 8) ? 11 : 10);
        var moved = RightAngles.Round(tops, _ => true);
        Column[] cut = [(3, 3), (4, 3), (3, 4), (8, 3), (7, 3), (8, 4), (3, 8), (4, 8), (3, 7), (8, 8), (7, 8), (8, 7)];
        await Assert.That(moved.Keys.ToHashSet()).IsEquivalentTo(cut.ToHashSet());
        await Assert.That(moved.Values.All(top => top == 10)).IsTrue();
    }

    [Test]
    public async Task Each_corner_of_a_sunk_square_is_filled_a_block()
    {
        var tops = Ground(12, 12, (x, z) => Inside(x, z, 3, 3, 8, 8) ? 10 : 11);
        var moved = RightAngles.Round(tops, _ => true);
        await Assert.That(moved.Count).IsEqualTo(12);
        await Assert.That(moved.Values.All(top => top == 11)).IsTrue();
        await Assert.That(moved.ContainsKey((3, 3))).IsTrue();
    }

    [Test]
    public async Task A_corner_whose_edges_run_three_and_four_blocks_is_rounded_and_one_two_blocks_short_is_not()
    {
        var smallest = Ground(12, 12, (x, z) => Inside(x, z, 3, 3, 5, 6) ? 11 : 10);
        await Assert.That(RightAngles.Round(smallest, _ => true)).IsNotEmpty();

        var narrow = Ground(12, 12, (x, z) => Inside(x, z, 3, 3, 4, 8) ? 11 : 10);
        await Assert.That(RightAngles.Round(narrow, _ => true)).IsEmpty();
    }

    [Test]
    public async Task A_column_that_may_not_move_keeps_its_top()
    {
        var tops = Ground(12, 12, (x, z) => Inside(x, z, 3, 3, 8, 8) ? 11 : 10);
        var moved = RightAngles.Round(tops, cell => cell != (3, 3));
        await Assert.That(moved.ContainsKey((3, 3))).IsFalse();
        await Assert.That(moved.ContainsKey((4, 3))).IsTrue();
    }

    [Test]
    public async Task A_slope_with_no_corner_is_left_as_it_stands()
    {
        var tops = Ground(12, 12, (x, z) => 10 + x / 3);
        await Assert.That(RightAngles.Round(tops, _ => true)).IsEmpty();
    }
}
