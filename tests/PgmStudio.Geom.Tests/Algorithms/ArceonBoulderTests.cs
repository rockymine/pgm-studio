using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests.Algorithms;

/// <summary>
/// The Arceon boulder: one piece, the same rock for the same seed and another for another, about as big as its
/// size, and laid on the ground it stands on up to the steepest ground a boulder lies on.
/// </summary>
public sealed class ArceonBoulderTests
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
            var body = ArceonBoulder.Body(size, seed, Slope(20));
            await Assert.That(BlockPieces.Largest(body).Count).IsEqualTo(body.Count);
        }
    }

    [Test]
    public async Task The_same_seed_builds_the_same_rock_and_another_seed_another()
    {
        var first = ArceonBoulder.Body(8, 11, (0, 0));
        var again = ArceonBoulder.Body(8, 11, (0, 0));
        var other = ArceonBoulder.Body(8, 12, (0, 0));

        await Assert.That(first.SetEquals(again)).IsTrue();
        await Assert.That(first.SetEquals(other)).IsFalse();
    }

    [Test]
    public async Task A_body_spans_between_its_size_and_twice_its_size_on_every_axis()
    {
        foreach (var seed in Seeds)
        foreach (var size in new[] { 4.0, 8.0, 13.0 })
        {
            var body = ArceonBoulder.Body(size, seed, (0, 0));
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
            var laid = ArceonBoulder.Laid(8, seed, rise);
            foreach (var column in laid.GroupBy(block => (block.X, block.Z)))
            {
                var ground = (int)Math.Round(rise.X * column.Key.X + rise.Z * column.Key.Z);
                var lowest = column.Min(block => block.Y);
                await Assert.That(lowest).IsEqualTo(ground - ArceonBoulder.Bed);
            }
            foreach (var block in laid)
                await Assert.That(block.Buried).IsEqualTo(block.Y < (int)Math.Round(rise.X * block.X + rise.Z * block.Z));
        }
    }

    [Test]
    public async Task A_rock_on_a_slope_is_turned_with_it()
    {
        var level = ArceonBoulder.Body(8, 5, (0, 0));
        var tipped = ArceonBoulder.Body(8, 5, Slope(30));

        await Assert.That(tipped.SetEquals(level)).IsFalse();
    }

    [Test]
    public async Task Ground_steeper_than_the_steepest_lie_lays_the_rock_at_the_steepest_lie()
    {
        var atLimit = ArceonBoulder.Body(8, 9, Slope(ArceonBoulder.SteepestLie));
        var steeper = ArceonBoulder.Body(8, 9, Slope(60));

        await Assert.That(steeper.SetEquals(atLimit)).IsTrue();
    }
}
