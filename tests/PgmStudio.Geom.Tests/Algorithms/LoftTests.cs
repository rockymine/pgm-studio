using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests.Algorithms;

/// <summary>Arceon's loft: the blocks under a surface drawn through frames of clicks.</summary>
public sealed class LoftTests
{
    private static IReadOnlyList<Vec3> Frame(params (double X, double Y, double Z)[] clicks)
        => [.. clicks.Select(click => new Vec3(click.X, click.Y, click.Z))];

    [Test]
    public async Task A_loft_between_two_straight_parallel_frames_is_the_ruled_plane_between_them()
    {
        // From x = 0 at height 10 to x = 12 at height 16, the same line at z = 0 and z = 8.
        var blocks = Loft.Blocks([Frame((0, 10, 0), (12, 16, 0)), Frame((0, 10, 8), (12, 16, 8))], perBlock: 4);
        foreach (var (x, y, z) in blocks)
        {
            await Assert.That(z).IsBetween(0, 8);
            await Assert.That(x).IsBetween(0, 12);
            var plane = 10.5 + x * 0.5;
            await Assert.That(Math.Abs(y + 0.5 - plane)).IsLessThanOrEqualTo(1.0);
        }
        var columns = blocks.Select(block => (block.X, block.Z)).ToHashSet();
        await Assert.That(columns.Count).IsEqualTo(13 * 9);
    }

    [Test]
    public async Task Every_column_of_a_level_loft_is_one_block_at_the_frames_height()
    {
        var blocks = Loft.Blocks([Frame((0, 10, 0), (10, 10, 0)), Frame((0, 10, 8), (10, 10, 8))], perBlock: 4);
        await Assert.That(blocks.All(block => block.Y == 10)).IsTrue();
        await Assert.That(blocks.Distinct().Count()).IsEqualTo(11 * 9);
    }

    [Test]
    public async Task Frames_of_different_click_counts_keep_every_click()
    {
        var first = Frame((0, 5, 0), (6, 7, 1), (12, 5, 0));
        var last = Frame((1, 5, 13), (5, 6, 12), (9, 7, 13), (13, 5, 12));
        var blocks = Loft.Blocks([first, last], perBlock: 4).ToHashSet();
        foreach (var click in first.Concat(last))
            await Assert.That(blocks.Contains(((int)click.X, (int)click.Y, (int)click.Z))).IsTrue();
    }

    [Test]
    public async Task A_small_loft_sets_the_blocks_arceon_sets()
    {
        // pgmvox's arceon.loft over these frames at one sample a block draws 24 samples on these seven blocks.
        var blocks = Loft.Blocks([[new Vec3(0, 5, 0), new Vec3(2, 6, 0)], [new Vec3(0, 5, 2), new Vec3(2, 7, 2)]], perBlock: 1);
        await Assert.That(blocks.Count).IsEqualTo(24);
        await Assert.That(blocks.ToHashSet().SetEquals([(0, 5, 0), (0, 5, 1), (0, 5, 2), (2, 6, 0), (2, 6, 1), (2, 7, 1), (2, 7, 2)])).IsTrue();
    }
}
