using PgmStudio.Build.Solve;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Solve;

/// <summary>Tall differences graded: one of six blocks or more settles into steps of one and two around it, filled
/// at its foot more than cut at its top, and a lower step or a held wall is left.</summary>
public sealed class SettlingTests
{
    private static Dictionary<Column, int> Ground(int width, int depth, Func<int, int, int> top)
    {
        var surface = new Dictionary<Column, int>();
        for (var x = 0; x < width; x++)
            for (var z = 0; z < depth; z++)
                surface[(x, z)] = top(x, z);
        return surface;
    }

    private static Dictionary<Column, int> Applied(Dictionary<Column, int> tops, Dictionary<Column, int> moved)
    {
        var after = new Dictionary<Column, int>(tops);
        foreach (var (cell, top) in moved) after[cell] = top;
        return after;
    }

    private static int Tallest(Dictionary<Column, int> tops) =>
        tops.Max(entry => new[] { (1, 0), (0, 1) }.Select(step => entry.Key.Shifted(step.Item1, step.Item2))
            .Where(tops.ContainsKey).Select(next => Math.Abs(tops[next] - entry.Value)).DefaultIfEmpty(0).Max());

    // A face of seven blocks across the board at x 10, the ground falling a block per two columns beyond it.
    private static Dictionary<Column, int> Faced() => Ground(24, 12, (x, z) => x < 10 ? 20 : 13 - (x - 10) / 2);

    [Test]
    public async Task A_wall_settles_into_steps_of_two_at_most_filled_more_than_cut()
    {
        var tops = Faced();
        var moved = Settling.OfTallDifferences(tops, _ => true);
        var after = Applied(tops, moved);

        await Assert.That(Tallest(tops)).IsEqualTo(7);
        await Assert.That(Tallest(after)).IsLessThanOrEqualTo(Settling.Talus);
        var raised = moved.Sum(entry => Math.Max(0, entry.Value - tops[entry.Key]));
        var cut = moved.Sum(entry => Math.Max(0, tops[entry.Key] - entry.Value));
        await Assert.That(raised).IsGreaterThan(cut);
    }

    [Test]
    public async Task A_step_under_a_wall_is_left_as_it_stands()
    {
        var tops = Ground(24, 12, (x, z) => x < 10 ? 18 : 13);
        await Assert.That(Settling.OfTallDifferences(tops, _ => true)).IsEmpty();
    }

    [Test]
    public async Task A_wall_whose_top_may_not_move_is_left_as_it_stands()
    {
        var tops = Faced();
        await Assert.That(Settling.OfTallDifferences(tops, cell => cell.X >= 10)).IsEmpty();
    }

    [Test]
    public async Task Only_ground_within_reach_of_a_wall_settles()
    {
        var tops = Faced();
        var moved = Settling.OfTallDifferences(tops, _ => true);
        await Assert.That(moved.Keys.All(cell => Math.Abs(cell.X - 9.5) <= Settling.Reach + 1)).IsTrue();
    }
}
