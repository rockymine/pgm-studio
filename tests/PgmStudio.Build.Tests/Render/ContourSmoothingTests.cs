using PgmStudio.Geom.Algorithms;

using PgmStudio.Geom;
using PgmStudio.Build.Render;

namespace PgmStudio.Build.Tests.Render;

/// <summary>Contours smoothed: every height line cleared of arms under three blocks wide, all heights at once.</summary>
public sealed class ContourSmoothingTests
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

    private static int Count(Dictionary<(int X, int Z), int> surface, params GroundArtefactKind[] kinds)
        => GroundArtefacts.Find(surface).Where(artefact => kinds.Contains(artefact.Kind)).Sum(artefact => artefact.Cells.Count);

    [Test]
    public async Task A_raised_arm_two_blocks_wide_is_taken_off_and_one_three_wide_stays()
    {
        static Func<int, int, int> Arm(int width) => (x, z) => z < 8 || x >= 8 && x < 8 + width && z < 16 ? 12 : 10;
        var narrow = SingleArm(2);
        await Assert.That(narrow.Keys.All(cell => cell.Z >= 8 && cell.X is 8 or 9)).IsTrue();
        await Assert.That(narrow.Values.All(top => top == 10)).IsTrue();
        await Assert.That(SingleArm(3)).IsEmpty();

        static Dictionary<(int X, int Z), int> SingleArm(int width) => ContourSmoothing.Smooth(Ground(24, 24, Arm(width)), _ => true);
    }

    [Test]
    public async Task A_sunk_gully_one_block_wide_is_filled()
    {
        var tops = Ground(24, 24, (x, z) => x == 11 && z is >= 4 and <= 18 ? 9 : 12);
        var moved = ContourSmoothing.Smooth(tops, _ => true);
        await Assert.That(moved.Count).IsEqualTo(15);
        await Assert.That(moved.Values.All(top => top == 12)).IsTrue();
    }

    [Test]
    public async Task A_plateau_and_a_wide_slope_are_left_as_they_stand()
    {
        var plateau = Ground(24, 24, (x, z) => x is >= 6 and <= 17 && z is >= 6 and <= 17 ? 15 : 10);
        await Assert.That(ContourSmoothing.Smooth(plateau, _ => true)).IsEmpty();
        var slope = Ground(24, 24, (x, _) => 10 + x / 3);
        await Assert.That(ContourSmoothing.Smooth(slope, _ => true)).IsEmpty();
    }

    [Test]
    public async Task Ground_that_may_not_move_stays_and_the_outline_is_no_edge()
    {
        var tops = Ground(24, 24, (x, z) => z < 8 || x is 8 or 9 && z < 16 ? 12 : 10);
        var moved = ContourSmoothing.Smooth(tops, cell => cell.Z < 12);
        await Assert.That(moved.Keys.All(cell => cell.Z < 12)).IsTrue();

        var edge = Ground(12, 12, (x, _) => x <= 4 ? 14 : 10);
        await Assert.That(ContourSmoothing.Smooth(edge, _ => true)).IsEmpty();
    }

    [Test]
    public async Task Noisy_ground_loses_its_thin_arms_and_gains_no_single_block()
    {
        var random = new Random(11);
        var tops = Ground(48, 48, (x, z) => 10 + (int)Math.Round(4 * Math.Sin(x / 7.0) * Math.Cos(z / 9.0)) + (random.NextDouble() < 0.1 ? random.Next(-2, 3) : 0));
        var after = Applied(tops, ContourSmoothing.Smooth(tops, _ => true));
        var arms = new[] { GroundArtefactKind.Finger, GroundArtefactKind.Gully, GroundArtefactKind.Ridge, GroundArtefactKind.Trench };
        var single = new[] { GroundArtefactKind.Hole, GroundArtefactKind.LoneBlock, GroundArtefactKind.SpurTip, GroundArtefactKind.Indent };
        await Assert.That(Count(after, arms)).IsLessThan(Count(tops, arms) / 3);
        await Assert.That(Count(after, single)).IsLessThanOrEqualTo(Count(tops, single));
    }

    [Test]
    public async Task A_half_turned_ground_stays_half_turned()
    {
        var random = new Random(5);
        var half = Ground(20, 40, (_, _) => 10 + random.Next(0, 4));
        var tops = new Dictionary<(int X, int Z), int>(half);
        foreach (var ((x, z), top) in half) tops[(-x - 1, -z - 1)] = top;
        var after = Applied(tops, ContourSmoothing.Smooth(tops, _ => true));
        foreach (var ((x, z), top) in after) await Assert.That(after[(-x - 1, -z - 1)]).IsEqualTo(top);
    }
}
