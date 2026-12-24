using PgmStudio.Geom;

namespace PgmStudio.Geom.Tests;

/// <summary>Which points a disc holds and where a move comes from.</summary>
public sealed class DiscTests
{
    [Test]
    public async Task A_disc_holds_the_points_within_its_radius_of_its_centre_and_its_edge_only_when_told()
    {
        var disc = new Disc(10, -4, 5);
        await Assert.That(disc.HoldsPoint(13, 0)).IsTrue();
        await Assert.That((disc with { Edge = false }).HoldsPoint(13, 0)).IsFalse();
        await Assert.That((disc with { Edge = false }).HoldsPoint(12, -1)).IsTrue();
        await Assert.That(disc.HoldsPoint(14, 0)).IsFalse();
    }

    [Test]
    public async Task The_radius_of_an_area_is_the_one_of_the_disc_that_covers_it() =>
        await Assert.That(Disc.RadiusOf(9 * Math.PI)).IsEqualTo(3).Within(1e-12);

    [Test]
    public async Task The_source_of_a_moved_point_is_the_point_before_the_move() =>
        await Assert.That(new Translation(2.5, -3).Source(4, 1)).IsEqualTo((1.5, 4.0));
}
