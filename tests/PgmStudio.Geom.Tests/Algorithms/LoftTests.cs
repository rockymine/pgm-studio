using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests.Algorithms;

/// <summary>Arceon's loft: the blocks under a surface drawn through lines of points.</summary>
public sealed class LoftTests
{
    // A line through the middle of the blocks named.
    private static Shape Line(params (int X, int Y, int Z)[] blocks)
        => Shape.Line([.. blocks.Select(block => new[] { block.X + 0.5, block.Z + 0.5, block.Y })], 0);

    [Test]
    public async Task A_loft_between_two_straight_parallel_lines_is_the_ruled_plane_between_them()
    {
        // From x = 0 at height 10 to x = 12 at height 16, the same line at z = 0 and z = 8.
        var blocks = Loft.Blocks([Line((0, 10, 0), (12, 16, 0)), Line((0, 10, 8), (12, 16, 8))], perBlock: 4);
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
    public async Task Every_column_of_a_level_loft_is_one_block_at_the_lines_height()
    {
        var blocks = Loft.Blocks([Line((0, 10, 0), (10, 10, 0)), Line((0, 10, 8), (10, 10, 8))], perBlock: 4);
        await Assert.That(blocks.All(block => block.Y == 10)).IsTrue();
        await Assert.That(blocks.Distinct().Count()).IsEqualTo(11 * 9);
    }

    [Test]
    public async Task Lines_of_different_point_counts_keep_every_point()
    {
        var first = Line((0, 5, 0), (6, 7, 1), (12, 5, 0));
        var last = Line((1, 5, 13), (5, 6, 12), (9, 7, 13), (13, 5, 12));
        var blocks = Loft.Blocks([first, last], perBlock: 4).ToHashSet();
        foreach (var point in first.Points.Concat(last.Points))
            await Assert.That(blocks.Contains(((int)point[0], (int)point[2], (int)point[1]))).IsTrue();
    }

    [Test]
    public async Task A_small_loft_sets_the_blocks_arceon_sets()
    {
        // pgmvox's arceon.loft over these lines at one sample a block draws 24 samples on these seven blocks.
        var blocks = Loft.Blocks([Line((0, 5, 0), (2, 6, 0)), Line((0, 5, 2), (2, 7, 2))], perBlock: 1);
        await Assert.That(blocks.Count).IsEqualTo(24);
        await Assert.That(blocks.ToHashSet().SetEquals([(0, 5, 0), (0, 5, 1), (0, 5, 2), (2, 6, 0), (2, 6, 1), (2, 7, 1), (2, 7, 2)])).IsTrue();
    }
}
