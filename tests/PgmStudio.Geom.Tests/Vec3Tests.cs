using PgmStudio.Geom;

namespace PgmStudio.Geom.Tests;

public class Vec3Tests
{
    [Test]
    public async Task A_move_carries_a_point_along_the_ground()
        => await Assert.That(new Vec3(2, 9, -3).Moves(10, 10)).IsEqualTo((12.0, 7.0));

    [Test]
    [Arguments(0.4, -0.4, true)]
    [Arguments(0.5, 0.0, false)]
    [Arguments(0.0, 0.6, false)]
    public async Task A_point_is_beside_another_where_both_axes_are_near(double x, double z, bool beside)
        => await Assert.That(new Vec3(1, 0, 1).Beside(new Vec3(1 + x, 50, 1 + z), 0.5)).IsEqualTo(beside);
}
