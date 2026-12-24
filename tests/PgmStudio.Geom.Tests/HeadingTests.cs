using PgmStudio.Geom;

namespace PgmStudio.Geom.Tests;

/// <summary>Minecraft yaw convention: 0 → +Z (south), 90 → -X (west), 180 → -Z (north), -90 → +X (east).</summary>
public sealed class HeadingTests
{
    [Test]
    [Arguments(0, 0, 0, 10, 0.0)]      // look +Z (south)
    [Arguments(0, 0, 0, -10, 180.0)]   // look -Z (north)
    [Arguments(0, 0, 10, 0, -90.0)]    // look +X (east)
    [Arguments(0, 0, -10, 0, 90.0)]    // look -X (west)
    public async Task CardinalDirections(double x, double z, double tx, double tz, double expected)
    {
        await Assert.That(Heading.YawTo(x, z, tx, tz)).IsEqualTo(expected).Within(1e-9);
    }

    [Test]
    public async Task SoutheastIsHalfwayBetweenSouthAndEast()
    {
        // +X and +Z equally → between south (0) and east (-90) → -45.
        await Assert.That(Heading.YawTo(0, 0, 10, 10)).IsEqualTo(-45.0).Within(1e-9);
    }

    [Test]
    public async Task CoincidentTarget_isZero()
    {
        await Assert.That(Heading.YawTo(5, 5, 5, 5)).IsEqualTo(0.0);
    }

    [Test]
    public async Task TranslationInvariant_dependsOnlyOnDelta()
    {
        await Assert.That(Heading.YawTo(100, 200, 110, 200)).IsEqualTo(Heading.YawTo(0, 0, 10, 0)).Within(1e-9);
    }

    [Test]
    [Arguments(270.0, -90.0)]
    [Arguments(-270.0, 90.0)]
    [Arguments(180.0, 180.0)]
    [Arguments(-180.0, 180.0)]
    [Arguments(540.0, 180.0)]
    [Arguments(-45.0, -45.0)]
    public async Task Wrap_bringsAnyYawIntoTheGamesRange(double yaw, double expected)
    {
        await Assert.That(Heading.Wrap(yaw)).IsEqualTo(expected).Within(1e-9);
    }

    [Test]
    [Arguments(0, 10, 0, 0, 0, 0, 90.0)]     // straight down
    [Arguments(0, 0, 0, 0, 10, 0, -90.0)]    // straight up
    [Arguments(0, 10, 0, 10, 0, 0, 45.0)]    // down a 45° slope
    [Arguments(0, 5, 0, 0, 5, 10, 0.0)]      // level
    public async Task Pitch_isDegreesBelowTheHorizon(double x, double y, double z, double tx, double ty, double tz, double expected)
    {
        await Assert.That(Heading.PitchTo(x, y, z, tx, ty, tz)).IsEqualTo(expected).Within(1e-9);
    }

    [Test]
    public async Task YawTo_isAlwaysInTheGamesRange()
    {
        for (var degrees = 0; degrees < 360; degrees += 15)
        {
            var radians = degrees * Math.PI / 180;
            var yaw = Heading.YawTo(0, 0, Math.Cos(radians), Math.Sin(radians));
            await Assert.That(yaw > -180 && yaw <= 180).IsTrue();
        }
    }

    [Test]
    [Arguments(0, Side.South)]
    [Arguments(90, Side.West)]
    [Arguments(180, Side.North)]
    [Arguments(-90, Side.East)]
    [Arguments(30, Side.South)]
    [Arguments(300, Side.East)]
    public async Task A_yaw_looks_toward_one_side_most(double yaw, Side side)
        => await Assert.That(Heading.SideOf(yaw)).IsEqualTo(side);

    [Test]
    [Arguments(0.0, 0.0)]
    [Arguments(90.0, 30.0)]
    [Arguments(-135.0, -20.0)]
    public async Task A_direction_turns_back_into_the_yaw_and_pitch_it_came_from(double yaw, double pitch)
    {
        var (x, y, z) = Heading.Direction(yaw, pitch);

        await Assert.That(Heading.YawTo(0, 0, x, z)).IsEqualTo(yaw).Within(1e-9);
        await Assert.That(Heading.PitchTo(0, 0, 0, x, y, z)).IsEqualTo(pitch).Within(1e-9);
    }

    [Test]
    [Arguments(-90, 270)]
    [Arguments(360, 0)]
    [Arguments(725, 5)]
    public async Task A_yaw_comes_into_one_full_turn(double yaw, double turned)
        => await Assert.That(Heading.FullTurn(yaw)).IsEqualTo(turned);

    [Test]
    public async Task A_yaw_turns_as_the_way_it_looks_does()
    {
        foreach (var turn in Enum.GetValues<Turn>())
            foreach (var yaw in new[] { 0.0, 30, 90, 145, 270 })
            {
                var (turned, looked) = (Heading.Direction(Heading.Turned(yaw, turn), 0), Heading.Direction(yaw, 0));
                var (x, z) = turn.Linear(looked.X, looked.Z);
                await Assert.That(turned.X).IsEqualTo(x).Within(1e-9);
                await Assert.That(turned.Z).IsEqualTo(z).Within(1e-9);
            }
        await Assert.That(Heading.Turned(90, Turn.FlipX)).IsEqualTo(270.0).Within(1e-9);
    }

    [Test]
    public async Task Two_directions_cross_in_the_one_square_to_both()
    {
        await Assert.That(new Vec3(1, 0, 0).Cross(new Vec3(0, 1, 0))).IsEqualTo(new Vec3(0, 0, 1));
        await Assert.That(new Vec3(0, 2, 0).Cross(new Vec3(3, 0, 0))).IsEqualTo(new Vec3(0, 0, -6));
        var (one, other) = (new Vec3(1, 2, 3), new Vec3(-4, 5, 0.5));
        await Assert.That(one.Cross(other).Dot(one)).IsEqualTo(0).Within(1e-12);
        await Assert.That(one.Cross(other).Dot(other)).IsEqualTo(0).Within(1e-12);
    }

    [Test]
    public async Task A_direction_turns_with_the_grid_and_keeps_its_height()
    {
        await Assert.That(new Vec3(0.3, 2, 0.7).Turned(Turn.Clockwise)).IsEqualTo(new Vec3(-0.7, 2, 0.3));
        await Assert.That(new Vec3(0.3, 2, 0.7).Turned(Turn.FlipZ)).IsEqualTo(new Vec3(0.3, 2, -0.7));
    }

    [Test]
    public async Task A_look_falls_by_its_pitch_over_a_distance_and_finds_that_pitch_again()
    {
        await Assert.That(Heading.Drop(45, 10)).IsEqualTo(10.0).Within(1e-9);
        await Assert.That(Heading.Drop(0, 10)).IsEqualTo(0.0);
        await Assert.That(Heading.Drop(-30, 4)).IsLessThan(0.0);
        await Assert.That(Heading.PitchTo(0, Heading.Drop(25, 8), 0, 8, 0, 0)).IsEqualTo(25.0).Within(1e-9);
    }
}
