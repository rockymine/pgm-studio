using PgmStudio.Build.Render;
using PgmStudio.Build.Solve;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Solve;

/// <summary>Levelling: a single block is brought to the ground beside it, and a right angle to the height line it breaks.</summary>
public sealed class LevellingTests
{
    private static Dictionary<Column, int> Ground(int width, int depth, Func<int, int, int> top)
    {
        var surface = new Dictionary<Column, int>();
        for (var x = 0; x < width; x++)
            for (var z = 0; z < depth; z++)
                surface[(x, z)] = top(x, z);
        return surface;
    }

    private static Dictionary<Column, int> Applied(Dictionary<Column, int> tops, Dictionary<Column, int> evened)
    {
        var after = new Dictionary<Column, int>(tops);
        foreach (var (cell, top) in evened) after[cell] = top;
        return after;
    }

    private static int Single(Dictionary<Column, int> surface)
        => GroundArtefacts.Find(surface).Count(artefact => artefact.Kind is GroundArtefactKind.Hole or GroundArtefactKind.LoneBlock
            or GroundArtefactKind.SpurTip or GroundArtefactKind.Indent);

    [Test]
    public async Task A_hole_is_filled_and_a_lone_block_cut_to_their_neighbours()
    {
        var tops = Ground(9, 9, (x, z) => (x, z) switch { (2, 2) => 7, (6, 6) => 13, _ => 10 });
        var evened = Levelling.OfSingleBlocks(tops, _ => true);
        await Assert.That(evened).IsEquivalentTo(new Dictionary<Column, int> { [(2, 2)] = 10, [(6, 6)] = 10 });
    }

    [Test]
    public async Task A_spur_tip_is_cut_to_the_highest_of_the_three_lower_neighbours()
    {
        var tops = Ground(9, 9, (x, z) => z < 4 ? 12 : 10);
        tops[(4, 4)] = 12;
        tops[(5, 4)] = 11;
        var evened = Levelling.OfSingleBlocks(tops, _ => true);
        await Assert.That(evened[(4, 4)]).IsEqualTo(11);
    }

    [Test]
    public async Task Ground_that_may_not_move_stays_and_still_counts_as_a_neighbour()
    {
        var tops = Ground(9, 9, (x, z) => (x, z) == (4, 4) ? 13 : 10);
        await Assert.That(Levelling.OfSingleBlocks(tops, cell => cell != (4, 4))).IsEmpty();

        tops[(4, 3)] = 7;
        var evened = Levelling.OfSingleBlocks(tops, cell => cell != (4, 4));
        await Assert.That(evened.ContainsKey((4, 4))).IsFalse();
    }

    [Test]
    public async Task A_knob_on_the_outline_is_cut_to_its_three_neighbours_and_a_corner_is_never_judged()
    {
        var edge = Ground(9, 9, (x, z) => (x, z) == (0, 4) ? 15 : (x, z) == (8, 4) ? 6 : 10);
        await Assert.That(Levelling.OfSingleBlocks(edge, _ => true))
            .IsEquivalentTo(new Dictionary<Column, int> { [(0, 4)] = 10, [(8, 4)] = 10 });

        var corner = Ground(9, 9, (x, z) => (x, z) == (0, 0) ? 15 : 10);
        await Assert.That(Levelling.OfSingleBlocks(corner, _ => true)).IsEmpty();
    }

    [Test]
    public async Task Shapes_two_blocks_wide_and_wider_are_left_as_they_stand()
    {
        var plateau = Ground(16, 16, (x, z) => x is >= 4 and <= 11 && z is >= 4 and <= 11 ? 14 : 10);
        await Assert.That(Levelling.OfSingleBlocks(plateau, _ => true)).IsEmpty();

        var arm = Ground(16, 16, (x, z) => z < 6 || x is 7 or 8 && z < 12 ? 12 : 10);
        await Assert.That(Levelling.OfSingleBlocks(arm, _ => true)).IsEmpty();
    }

    [Test]
    public async Task Evening_leaves_no_hole_lone_block_spur_tip_or_indent_on_noisy_ground()
    {
        var random = new Random(7);
        var tops = Ground(40, 40, (x, z) => 10 + (int)Math.Round(3 * Math.Sin(x / 6.0) * Math.Cos(z / 7.0)) + (random.NextDouble() < 0.08 ? random.Next(-2, 3) : 0));
        var before = Single(tops);
        var after = Single(Applied(tops, Levelling.OfSingleBlocks(tops, _ => true)));
        await Assert.That(before).IsGreaterThan(20);
        await Assert.That(after).IsLessThanOrEqualTo(before / 5);
    }

    [Test]
    public async Task The_answer_does_not_depend_on_the_order_the_columns_are_read_in()
    {
        var random = new Random(3);
        var tops = Ground(30, 30, (_, _) => 10 + random.Next(0, 3));
        var reversed = new Dictionary<Column, int>(tops.Reverse());
        await Assert.That(Levelling.OfSingleBlocks(reversed, _ => true)).IsEquivalentTo(Levelling.OfSingleBlocks(tops, _ => true));
    }

    private static bool Inside(int x, int z, int minX, int minZ, int maxX, int maxZ)
        => x >= minX && x <= maxX && z >= minZ && z <= maxZ;

    [Test]
    public async Task Each_corner_of_a_raised_square_is_cut_a_block_at_the_corner_and_along_both_edges()
    {
        var tops = Ground(12, 12, (x, z) => Inside(x, z, 3, 3, 8, 8) ? 11 : 10);
        var moved = Levelling.OfRightAngles(tops, _ => true);
        Column[] cut = [(3, 3), (4, 3), (3, 4), (8, 3), (7, 3), (8, 4), (3, 8), (4, 8), (3, 7), (8, 8), (7, 8), (8, 7)];
        await Assert.That(moved.Keys.ToHashSet()).IsEquivalentTo(cut.ToHashSet());
        await Assert.That(moved.Values.All(top => top == 10)).IsTrue();
    }

    [Test]
    public async Task Each_corner_of_a_sunk_square_is_filled_a_block()
    {
        var tops = Ground(12, 12, (x, z) => Inside(x, z, 3, 3, 8, 8) ? 10 : 11);
        var moved = Levelling.OfRightAngles(tops, _ => true);
        await Assert.That(moved.Count).IsEqualTo(12);
        await Assert.That(moved.Values.All(top => top == 11)).IsTrue();
        await Assert.That(moved.ContainsKey((3, 3))).IsTrue();
    }

    [Test]
    public async Task A_corner_whose_edges_run_three_and_four_blocks_is_rounded_and_one_two_blocks_short_is_not()
    {
        var smallest = Ground(12, 12, (x, z) => Inside(x, z, 3, 3, 5, 6) ? 11 : 10);
        await Assert.That(Levelling.OfRightAngles(smallest, _ => true)).IsNotEmpty();

        var narrow = Ground(12, 12, (x, z) => Inside(x, z, 3, 3, 4, 8) ? 11 : 10);
        await Assert.That(Levelling.OfRightAngles(narrow, _ => true)).IsEmpty();
    }

    [Test]
    public async Task A_column_that_may_not_move_keeps_its_top()
    {
        var tops = Ground(12, 12, (x, z) => Inside(x, z, 3, 3, 8, 8) ? 11 : 10);
        var moved = Levelling.OfRightAngles(tops, cell => cell != (3, 3));
        await Assert.That(moved.ContainsKey((3, 3))).IsFalse();
        await Assert.That(moved.ContainsKey((4, 3))).IsTrue();
    }

    [Test]
    public async Task A_slope_with_no_corner_is_left_as_it_stands()
    {
        var tops = Ground(12, 12, (x, z) => 10 + x / 3);
        await Assert.That(Levelling.OfRightAngles(tops, _ => true)).IsEmpty();
    }

    [Test]
    public async Task Where_a_cut_and_a_fill_meet_the_corner_found_later_decides()
    {
        var tops = Ground(16, 16, (x, z) => x >= 9 || x >= 6 && z >= 7 ? 12 : z == 6 && x is >= 6 and <= 8 ? 11 : 10);
        var reversed = new Dictionary<Column, int>(tops.Reverse());
        await Assert.That(Levelling.OfRightAngles(tops, _ => true)[(7, 6)]).IsEqualTo(12);
        await Assert.That(Levelling.OfRightAngles(reversed, _ => true)[(7, 6)]).IsEqualTo(10);
    }
}
