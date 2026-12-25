using PgmStudio.Build.Solve;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Solve;

/// <summary>Long step edges broken: pieces of a long straight edge move a block downhill, rising over a low riser and
/// cutting back over a tall one.</summary>
public sealed class LongEdgesTests
{
    private static Dictionary<Column, int> Ground(int width, int depth, Func<int, int, int> top)
    {
        var surface = new Dictionary<Column, int>();
        for (var x = 0; x < width; x++)
            for (var z = 0; z < depth; z++)
                surface[(x, z)] = top(x, z);
        return surface;
    }

    private static List<int> Pieces(IEnumerable<int> xs)
    {
        var sorted = xs.Order().ToList();
        var pieces = new List<int>();
        for (var at = 0; at < sorted.Count; at++)
            if (at == 0 || sorted[at] != sorted[at - 1] + 1) pieces.Add(1);
            else pieces[^1]++;
        return pieces;
    }

    [Test]
    public async Task Over_a_riser_one_block_high_pieces_of_the_ground_below_rise_onto_the_step()
    {
        var tops = Ground(24, 10, (x, z) => z >= 5 ? 11 : 10);
        var moved = EdgeShift.OfLongEdges(tops, _ => true, pass: 0);
        await Assert.That(moved).IsNotEmpty();
        await Assert.That(moved.Keys.All(cell => cell.Z == 4)).IsTrue();
        await Assert.That(moved.Values.All(top => top == 11)).IsTrue();
        foreach (var length in Pieces(moved.Keys.Select(cell => cell.X)))
            await Assert.That(length).IsBetween(EdgeShift.ShortestPiece, EdgeShift.LongestPiece);
    }

    [Test]
    public async Task Over_a_taller_riser_pieces_of_the_step_are_cut_back()
    {
        var tops = Ground(24, 10, (x, z) => z >= 5 ? 13 : 10);
        var moved = EdgeShift.OfLongEdges(tops, _ => true, pass: 0);
        await Assert.That(moved).IsNotEmpty();
        await Assert.That(moved.Keys.All(cell => cell.Z == 5)).IsTrue();
        await Assert.That(moved.Values.All(top => top == 12)).IsTrue();
    }

    [Test]
    public async Task An_edge_that_is_not_long_is_left_as_it_stands()
    {
        var tops = Ground(StraightEdges.Long - 1, 10, (x, z) => z >= 5 ? 11 : 10);
        await Assert.That(EdgeShift.OfLongEdges(tops, _ => true, pass: 0)).IsEmpty();
    }

    [Test]
    public async Task A_later_pass_breaks_the_edge_at_other_places()
    {
        var tops = Ground(40, 10, (x, z) => z >= 5 ? 11 : 10);
        var first = EdgeShift.OfLongEdges(tops, _ => true, pass: 0).Keys.ToHashSet();
        var second = EdgeShift.OfLongEdges(tops, _ => true, pass: 1).Keys.ToHashSet();
        await Assert.That(first.SetEquals(second)).IsFalse();
    }

    [Test]
    public async Task Where_a_rise_and_a_cut_meet_the_edge_found_later_decides()
    {
        // a ledge one wide: over it a riser of one, under it one of three
        var tops = Ground(40, 10, (x, z) => z >= 6 ? 14 : z == 5 ? 13 : 10);
        var moved = EdgeShift.OfLongEdges(tops, _ => true, pass: 0).Where(entry => entry.Key.Z == 5).ToList();
        await Assert.That(moved.Any(entry => entry.Value == 14)).IsTrue();
        await Assert.That(moved.Any(entry => entry.Value == 12)).IsTrue();

        var backward = EdgeShift.OfLongEdges(new Dictionary<Column, int>(tops.Reverse()), _ => true, pass: 0);
        await Assert.That(moved.Any(entry => backward.GetValueOrDefault(entry.Key, 13) != entry.Value)).IsTrue();
    }
}
