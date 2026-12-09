using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests.Algorithms;

/// <summary>Staircase creases jogged: where two staircases side by side stand a block apart and one of them is wide,
/// the lower half of the line between them is split off.</summary>
public sealed class StaircaseCreasesTests
{
    private static Dictionary<(int X, int Z), int> Ground(int width, int depth, Func<int, int, int> top)
    {
        var surface = new Dictionary<(int X, int Z), int>();
        for (var x = 0; x < width; x++)
            for (var z = 0; z < depth; z++)
                surface[(x, z)] = top(x, z);
        return surface;
    }

    private static Dictionary<(int X, int Z), int> Applied(Dictionary<(int X, int Z), int> tops, Dictionary<(int X, int Z), int> moved)
    {
        var after = new Dictionary<(int X, int Z), int>(tops);
        foreach (var (cell, top) in moved) after[cell] = top;
        return after;
    }

    // Two staircases five columns wide falling along z, the one at x >= 5 a block lower.
    private static Dictionary<(int X, int Z), int> Offset() => Ground(10, 12, (x, z) => (x < 5 ? 30 : 29) - z);

    [Test]
    public async Task Two_wide_staircases_a_block_apart_meet_in_one_crease_as_long_as_the_slope()
    {
        var creases = StaircaseCreases.Find(Offset());
        await Assert.That(creases.Count).IsEqualTo(1);
        await Assert.That(creases[0].Cells.Count).IsEqualTo(12);
        await Assert.That(creases[0].Cells.All(cell => cell.X == 4)).IsTrue();
        await Assert.That(creases[0].Width).IsEqualTo(5);
    }

    [Test]
    public async Task The_lower_staircase_rises_a_block_beside_the_lower_half_and_the_crease_gets_shorter()
    {
        var tops = Offset();
        var moved = StaircaseCreases.Jog(tops, _ => true);
        await Assert.That(moved).IsNotEmpty();
        foreach (var (cell, top) in moved) await Assert.That(top).IsEqualTo(tops[cell] + 1);
        await Assert.That(moved.Keys.All(cell => cell.X >= 5)).IsTrue();
        var longest = StaircaseCreases.Find(Applied(tops, moved)).Select(crease => crease.Cells.Count).DefaultIfEmpty(0).Max();
        await Assert.That(longest).IsLessThan(12);
    }

    [Test]
    public async Task Creases_between_narrow_staircases_are_left_as_they_stand()
    {
        var narrow = Ground(12, 12, (x, z) => 30 - z - x / 2 % 2);
        await Assert.That(StaircaseCreases.Find(narrow)).IsNotEmpty();
        await Assert.That(StaircaseCreases.Jog(narrow, _ => true)).IsEmpty();
    }

    [Test]
    public async Task A_flat_edge_a_block_high_is_no_crease()
    {
        var flat = Ground(10, 12, (x, z) => x < 5 ? 11 : 10);
        await Assert.That(StaircaseCreases.Find(flat)).IsEmpty();
    }

    [Test]
    public async Task A_column_that_may_not_move_keeps_its_top()
    {
        var moved = StaircaseCreases.Jog(Offset(), cell => cell.X != 5);
        await Assert.That(moved.Keys.Any(cell => cell.X == 5)).IsFalse();
    }
}
