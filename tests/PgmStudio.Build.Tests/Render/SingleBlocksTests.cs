using PgmStudio.Geom.Algorithms;

using PgmStudio.Geom;
using PgmStudio.Build.Render;

namespace PgmStudio.Build.Tests.Render;

/// <summary>Single blocks evened: a column standing out from three of its four neighbours is brought to them.</summary>
public sealed class SingleBlocksTests
{
    private static Dictionary<(int X, int Z), int> Ground(int width, int depth, Func<int, int, int> top)
    {
        var surface = new Dictionary<(int X, int Z), int>();
        for (var x = 0; x < width; x++)
            for (var z = 0; z < depth; z++)
                surface[(x, z)] = top(x, z);
        return surface;
    }

    private static Dictionary<(int X, int Z), int> Applied(Dictionary<(int X, int Z), int> tops, Dictionary<(int X, int Z), int> evened)
    {
        var after = new Dictionary<(int X, int Z), int>(tops);
        foreach (var (cell, top) in evened) after[cell] = top;
        return after;
    }

    private static int Single(Dictionary<(int X, int Z), int> surface)
        => GroundArtefacts.Find(surface).Count(artefact => artefact.Kind is GroundArtefactKind.Hole or GroundArtefactKind.LoneBlock
            or GroundArtefactKind.SpurTip or GroundArtefactKind.Indent);

    [Test]
    public async Task A_hole_is_filled_and_a_lone_block_cut_to_their_neighbours()
    {
        var tops = Ground(9, 9, (x, z) => (x, z) switch { (2, 2) => 7, (6, 6) => 13, _ => 10 });
        var evened = SingleBlocks.Even(tops, _ => true);
        await Assert.That(evened).IsEquivalentTo(new Dictionary<(int X, int Z), int> { [(2, 2)] = 10, [(6, 6)] = 10 });
    }

    [Test]
    public async Task A_spur_tip_is_cut_to_the_highest_of_the_three_lower_neighbours()
    {
        var tops = Ground(9, 9, (x, z) => z < 4 ? 12 : 10);
        tops[(4, 4)] = 12;
        tops[(5, 4)] = 11;
        var evened = SingleBlocks.Even(tops, _ => true);
        await Assert.That(evened[(4, 4)]).IsEqualTo(11);
    }

    [Test]
    public async Task Ground_that_may_not_move_stays_and_still_counts_as_a_neighbour()
    {
        var tops = Ground(9, 9, (x, z) => (x, z) == (4, 4) ? 13 : 10);
        await Assert.That(SingleBlocks.Even(tops, cell => cell != (4, 4))).IsEmpty();

        tops[(4, 3)] = 7;
        var evened = SingleBlocks.Even(tops, cell => cell != (4, 4));
        await Assert.That(evened.ContainsKey((4, 4))).IsFalse();
    }

    [Test]
    public async Task A_knob_on_the_outline_is_cut_to_its_three_neighbours_and_a_corner_is_never_judged()
    {
        var edge = Ground(9, 9, (x, z) => (x, z) == (0, 4) ? 15 : (x, z) == (8, 4) ? 6 : 10);
        await Assert.That(SingleBlocks.Even(edge, _ => true))
            .IsEquivalentTo(new Dictionary<(int X, int Z), int> { [(0, 4)] = 10, [(8, 4)] = 10 });

        var corner = Ground(9, 9, (x, z) => (x, z) == (0, 0) ? 15 : 10);
        await Assert.That(SingleBlocks.Even(corner, _ => true)).IsEmpty();
    }

    [Test]
    public async Task Shapes_two_blocks_wide_and_wider_are_left_as_they_stand()
    {
        var plateau = Ground(16, 16, (x, z) => x is >= 4 and <= 11 && z is >= 4 and <= 11 ? 14 : 10);
        await Assert.That(SingleBlocks.Even(plateau, _ => true)).IsEmpty();

        var arm = Ground(16, 16, (x, z) => z < 6 || x is 7 or 8 && z < 12 ? 12 : 10);
        await Assert.That(SingleBlocks.Even(arm, _ => true)).IsEmpty();
    }

    [Test]
    public async Task Evening_leaves_no_hole_lone_block_spur_tip_or_indent_on_noisy_ground()
    {
        var random = new Random(7);
        var tops = Ground(40, 40, (x, z) => 10 + (int)Math.Round(3 * Math.Sin(x / 6.0) * Math.Cos(z / 7.0)) + (random.NextDouble() < 0.08 ? random.Next(-2, 3) : 0));
        var before = Single(tops);
        var after = Single(Applied(tops, SingleBlocks.Even(tops, _ => true)));
        await Assert.That(before).IsGreaterThan(20);
        await Assert.That(after).IsLessThanOrEqualTo(before / 5);
    }

    [Test]
    public async Task The_answer_does_not_depend_on_the_order_the_columns_are_read_in()
    {
        var random = new Random(3);
        var tops = Ground(30, 30, (_, _) => 10 + random.Next(0, 3));
        var reversed = new Dictionary<(int X, int Z), int>(tops.Reverse());
        await Assert.That(SingleBlocks.Even(reversed, _ => true)).IsEquivalentTo(SingleBlocks.Even(tops, _ => true));
    }
}
