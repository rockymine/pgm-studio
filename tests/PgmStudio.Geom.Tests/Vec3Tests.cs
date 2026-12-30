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

    [Test]
    [Arguments('x', 0, 0, 1, 0, -1, 0)]
    [Arguments('y', 1, 0, 0, 0, 0, -1)]
    [Arguments('z', 1, 0, 0, 0, 1, 0)]
    public async Task A_quarter_turn_about_an_axis_is_right_handed(char axis, double x, double y, double z,
        double toX, double toY, double toZ)
    {
        var turned = new Vec3(x, y, z).Rotated(axis, 90);

        await Assert.That((turned - new Vec3(toX, toY, toZ)).Length).IsLessThan(1e-9);
    }

    [Test]
    public async Task A_stretched_turn_of_an_eighth_keeps_the_reach_across()
    {
        var turned = new Vec3(1, 5, 0).Rotated('y', 45, stretched: true);

        await Assert.That(turned.X).IsEqualTo(1).Within(1e-9);
        await Assert.That(turned.Z).IsEqualTo(-1).Within(1e-9);
        await Assert.That(turned.Y).IsEqualTo(5);
    }
}
