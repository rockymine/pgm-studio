using PgmStudio.Build.Solve;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Solve;
/// <summary>Edges moved a block: a straight edge one block high smears downhill in blobs.</summary>
/// <summary>Wide staircases smeared: in a staircase repeating its steps over many rows, steps slide a block downhill
public sealed class EdgeShiftTests
{
    private static Dictionary<Column, int> Ground(int width, int depth, Func<int, int, int> top)
    {
        var surface = new Dictionary<Column, int>();
        for (var x = 0; x < width; x++)
            for (var z = 0; z < depth; z++)
                surface[(x, z)] = top(x, z);
        return surface;
    }

    [Test]
    public async Task Some_steps_of_a_wide_staircase_slide_a_block_downhill_and_the_rest_stay()
    {
        var tops = Ground(24, 24, (x, z) => 40 - x);
        var moved = EdgeShift.OfStraightEdges(tops, _ => true);
        await Assert.That(moved).IsNotEmpty();
        await Assert.That(moved.Count).IsLessThan(tops.Count(entry => entry.Key.X > 0));
        foreach (var (cell, top) in moved)
        {
            await Assert.That(top).IsEqualTo(tops[cell] + 1);
            await Assert.That(tops[(cell.X - 1, cell.Z)]).IsEqualTo(top);
        }
    }

    [Test]
    public async Task A_staircase_fewer_rows_wide_than_the_least_is_left_as_it_stands()
    {
        var narrow = Ground(24, EdgeShift.SmearedRun - 1, (x, z) => 40 - x);
        await Assert.That(EdgeShift.OfStraightEdges(narrow, _ => true)).IsEmpty();
    }

    [Test]
    public async Task The_same_ground_smears_the_same_way()
    {
        var tops = Ground(24, 24, (x, z) => 40 - x);
        await Assert.That(EdgeShift.OfStraightEdges(tops, _ => true)).IsEquivalentTo(EdgeShift.OfStraightEdges(tops, _ => true));
    }

    [Test]
    public async Task Ground_that_may_not_move_is_never_raised()
    {
        var tops = Ground(24, 24, (x, z) => 40 - x);
        await Assert.That(EdgeShift.OfStraightEdges(tops, cell => cell.Z >= 12).Keys.All(cell => cell.Z >= 12)).IsTrue();
    }
}
