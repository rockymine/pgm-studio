using PgmStudio.Build.Solve;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Build.Tests.Solve;

/// <summary>Long step edges broken: pieces of a long straight edge move a block downhill, rising over a low riser and
/// cutting back over a tall one.</summary>
public sealed class StepEdgesTests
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
        var moved = StepEdges.Break(tops, _ => true, pass: 0);
        await Assert.That(moved).IsNotEmpty();
        await Assert.That(moved.Keys.All(cell => cell.Z == 4)).IsTrue();
        await Assert.That(moved.Values.All(top => top == 11)).IsTrue();
        foreach (var length in Pieces(moved.Keys.Select(cell => cell.X)))
            await Assert.That(length).IsBetween(StepEdges.ShortestPiece, StepEdges.LongestPiece);
    }

    [Test]
    public async Task Over_a_taller_riser_pieces_of_the_step_are_cut_back()
    {
        var tops = Ground(24, 10, (x, z) => z >= 5 ? 13 : 10);
        var moved = StepEdges.Break(tops, _ => true, pass: 0);
        await Assert.That(moved).IsNotEmpty();
        await Assert.That(moved.Keys.All(cell => cell.Z == 5)).IsTrue();
        await Assert.That(moved.Values.All(top => top == 12)).IsTrue();
    }

    [Test]
    public async Task An_edge_shorter_than_the_longest_run_is_left_as_it_stands()
    {
        var tops = Ground(StepEdges.LongestRun - 1, 10, (x, z) => z >= 5 ? 11 : 10);
        await Assert.That(StepEdges.Break(tops, _ => true, pass: 0)).IsEmpty();
    }

    [Test]
    public async Task A_later_pass_breaks_the_edge_at_other_places()
    {
        var tops = Ground(40, 10, (x, z) => z >= 5 ? 11 : 10);
        var first = StepEdges.Break(tops, _ => true, pass: 0).Keys.ToHashSet();
        var second = StepEdges.Break(tops, _ => true, pass: 1).Keys.ToHashSet();
        await Assert.That(first.SetEquals(second)).IsFalse();
    }
}
