using PgmStudio.Build.Brushes;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Brushes;

/// <summary>
/// The boulder brush: one piece, the same rock for the same seed and another for another, about as big as its
/// size, and laid on the ground it stands on up to the steepest ground a boulder lies on.
/// </summary>
public sealed class BoulderTests
{
    private static readonly uint[] Seeds = [1, 2, 3, 1000, 1001, 77777];

    private static int Extent(IEnumerable<int> values) => values.Max() - values.Min() + 1;

    private static (double X, double Z) Slope(double degrees, double bearing = 0)
    {
        var rise = Math.Tan(degrees * Math.PI / 180);
        return (rise * Math.Cos(bearing), rise * Math.Sin(bearing));
    }

    [Test]
    public async Task Every_body_is_one_piece_joined_face_to_face()
    {
        foreach (var seed in Seeds)
        foreach (var size in new[] { 4.0, 8.0, 13.0 })
        {
            var body = Boulder.Body(size, seed, Slope(20));
            await Assert.That(BlockPieces.Largest(body).Count).IsEqualTo(body.Count);
        }
    }

    [Test]
    public async Task The_same_seed_builds_the_same_rock_and_another_seed_another()
    {
        var first = Boulder.Body(8, 11, (0, 0));
        var again = Boulder.Body(8, 11, (0, 0));
        var other = Boulder.Body(8, 12, (0, 0));

        await Assert.That(first.SetEquals(again)).IsTrue();
        await Assert.That(first.SetEquals(other)).IsFalse();
    }

    [Test]
    public async Task A_body_spans_between_its_size_and_twice_its_size_on_every_axis()
    {
        foreach (var seed in Seeds)
        foreach (var size in new[] { 4.0, 8.0, 13.0 })
        {
            var body = Boulder.Body(size, seed, (0, 0));
            foreach (var extent in new[] { Extent(body.Select(c => c.X)), Extent(body.Select(c => c.Y)), Extent(body.Select(c => c.Z)) })
                await Assert.That(extent).IsBetween((int)size, (int)(2 * size));
        }
    }

    /// <summary>On a 30° slope, each column of the laid rock reaches down to the bed course under the ground
    /// plane and no deeper, and only the bed is buried.</summary>
    [Test]
    public async Task A_laid_rock_follows_the_ground_under_it()
    {
        foreach (var seed in Seeds)
        foreach (var bearing in new[] { 0, Math.PI / 2, 2.4 })
        {
            var rise = Slope(30, bearing);
            var laid = Boulder.Laid(8, seed, rise);
            foreach (var column in laid.GroupBy(block => (block.X, block.Z)))
            {
                var ground = (int)Math.Round(rise.X * column.Key.X + rise.Z * column.Key.Z);
                var lowest = column.Min(block => block.Y);
                await Assert.That(lowest).IsEqualTo(ground - Boulder.Bed);
            }
            foreach (var block in laid)
                await Assert.That(block.Buried).IsEqualTo(block.Y < (int)Math.Round(rise.X * block.X + rise.Z * block.Z));
        }
    }

    [Test]
    public async Task A_rock_on_a_slope_is_turned_with_it()
    {
        var level = Boulder.Body(8, 5, (0, 0));
        var tipped = Boulder.Body(8, 5, Slope(30));

        await Assert.That(tipped.SetEquals(level)).IsFalse();
    }

    [Test]
    public async Task Ground_steeper_than_the_steepest_lie_lays_the_rock_at_the_steepest_lie()
    {
        var atLimit = Boulder.Body(8, 9, Slope(Boulder.SteepestLie));
        var steeper = Boulder.Body(8, 9, Slope(60));

        await Assert.That(steeper.SetEquals(atLimit)).IsTrue();
    }

    /// <summary>With no lumps every seed draws the same clean ball, as wide as it is tall and long.</summary>
    [Test]
    public async Task No_lumps_draws_a_clean_ball()
    {
        var ball = Boulder.Body(new BoulderPart(9, Lumps: 0), 1, (0, 0));
        var spans = new[] { Extent(ball.Select(c => c.X)), Extent(ball.Select(c => c.Y)), Extent(ball.Select(c => c.Z)) };
        await Assert.That(spans.Max() - spans.Min()).IsLessThanOrEqualTo(1);
        await Assert.That(spans.Min()).IsBetween(9, 12);
        foreach (var (x, y, z) in ball)
            await Assert.That(ball.Contains((-x, y, -z)) || ball.Contains((z, y, -x))).IsTrue();
    }

    /// <summary>A stretch makes an egg of a ball: half as tall again, and as wide as before.</summary>
    [Test]
    public async Task A_stretch_makes_an_egg_and_a_disc()
    {
        var ball = Boulder.Body(new BoulderPart(8, Lumps: 0), 1, (0, 0));
        var egg = Boulder.Body(new BoulderPart(8, Lumps: 0, Stretch: new Vec3(1, 1.5, 1)), 1, (0, 0));
        var disc = Boulder.Body(new BoulderPart(8, Lumps: 0, Stretch: new Vec3(1, 0.3, 1)), 1, (0, 0));

        await Assert.That(Extent(egg.Select(c => c.Y))).IsGreaterThanOrEqualTo(Extent(ball.Select(c => c.Y)) * 4 / 3);
        await Assert.That(Extent(egg.Select(c => c.X))).IsEqualTo(Extent(ball.Select(c => c.X)));
        await Assert.That(Extent(disc.Select(c => c.Y))).IsLessThanOrEqualTo(4);
        await Assert.That(Extent(disc.Select(c => c.X))).IsEqualTo(Extent(ball.Select(c => c.X)));
    }

    /// <summary>A part stands where its offset puts it, and parts laid together are one rock.</summary>
    [Test]
    public async Task Parts_laid_together_are_one_rock_with_each_part_at_its_offset()
    {
        BoulderPart[] parts = [new(6), new(4, Offset: new Vec3(0, 4, 0))];
        var laid = Boulder.Laid(parts, 5, (0, 0));
        var single = Boulder.Laid(6, 5, (0, 0));

        await Assert.That(laid.Max(block => block.Y)).IsGreaterThan(single.Max(block => block.Y) + 2);
        var cells = laid.Select(block => new BlockPlace(block.X, block.Y, block.Z)).ToHashSet();
        await Assert.That(BlockPieces.Largest(cells).Count).IsEqualTo(cells.Count);
    }
}
