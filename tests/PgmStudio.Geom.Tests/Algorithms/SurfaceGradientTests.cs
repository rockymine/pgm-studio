using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests.Algorithms;

/// <summary>The climb of a surface: which way it rises and by how much, the same plane its angle is read
/// from.</summary>
public sealed class SurfaceGradientTests
{
    [Test]
    public async Task A_ramp_rising_toward_plus_x_climbs_along_x_only()
    {
        var (riseX, riseZ) = SurfaceGradient.Rise((dx, _) => 2 * dx);

        await Assert.That(riseX).IsEqualTo(2.0);
        await Assert.That(riseZ).IsEqualTo(0.0);
    }

    [Test]
    public async Task A_ramp_falling_toward_plus_z_climbs_toward_minus_z()
    {
        var (riseX, riseZ) = SurfaceGradient.Rise((_, dz) => -dz);

        await Assert.That(riseX).IsEqualTo(0.0);
        await Assert.That(riseZ).IsEqualTo(-1.0);
    }

    [Test]
    public async Task The_angle_is_the_angle_of_the_climb()
    {
        int Top(int dx, int dz) => dx + dz;
        var (riseX, riseZ) = SurfaceGradient.Rise(Top);
        var degrees = Math.Atan(Math.Sqrt(riseX * riseX + riseZ * riseZ)) * 180 / Math.PI;

        await Assert.That(SurfaceGradient.Degrees(Top)).IsEqualTo((int)Math.Round(degrees));
    }
}
