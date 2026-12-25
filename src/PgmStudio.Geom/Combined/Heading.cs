namespace PgmStudio.Geom;

/// <summary>
/// Facing math in Minecraft's convention, the one PGM's spawn <c>yaw</c> and <c>pitch</c> are written in: yaw
/// 0 looks toward +Z (south) and turns clockwise, 90 west, 180 north and -90 east, always within (-180, 180];
/// pitch is degrees below the horizon, 90 straight down and -90 straight up.
/// </summary>
public static class Heading
{
    /// <summary>Any yaw in degrees brought into [0, 360).</summary>
    public static double FullTurn(double yaw) => ((yaw % 360.0) + 360.0) % 360.0;

    /// <summary>Any yaw in degrees brought into the game's (-180, 180].</summary>
    public static double Wrap(double yaw)
    {
        var turned = FullTurn(yaw);
        return turned > 180.0 ? turned - 360.0 : turned;
    }

    /// <summary>Yaw in degrees (range (-180, 180]) for an entity at (x,z) looking toward (tx,tz).
    /// Returns 0 when the target coincides with the source.</summary>
    public static double YawTo(double x, double z, double tx, double tz)
    {
        double dx = tx - x, dz = tz - z;
        if (dx == 0 && dz == 0) return 0;
        return Wrap(Math.Atan2(-dx, dz) * 180.0 / Math.PI);
    }

    /// <summary>The yaw, in [0, 360), that looks after <paramref name="turn"/> the way <paramref name="yaw"/> looked before it.</summary>
    public static double Turned(double yaw, Turn turn)
    {
        var facing = Direction(yaw, 0);
        var (x, z) = turn.Linear(facing.X, facing.Z);
        return FullTurn(YawTo(0, 0, x, z));
    }

    /// <summary>The unit direction an eye at a yaw and a pitch looks in.</summary>
    public static Vec3 Direction(double yaw, double pitch)
    {
        var level = Math.Cos(pitch * Math.PI / 180);
        return new(-Math.Sin(yaw * Math.PI / 180) * level, -Math.Sin(pitch * Math.PI / 180), Math.Cos(yaw * Math.PI / 180) * level);
    }

    /// <summary>How far a look at <paramref name="pitch"/> degrees falls over <paramref name="distance"/> along the ground.</summary>
    public static double Drop(double pitch, double distance) => distance * Math.Tan(pitch * Math.PI / 180);

    /// <summary>The side a yaw looks toward most.</summary>
    public static Side SideOf(double yaw) => Sides.Toward((0, 0), (-Math.Sin(yaw * Math.PI / 180), Math.Cos(yaw * Math.PI / 180)));

    /// <summary>Pitch in degrees (range [-90, 90], positive down) for an eye at (x,y,z) looking toward
    /// (tx,ty,tz). Returns 0 when the target coincides with the eye.</summary>
    public static double PitchTo(double x, double y, double z, double tx, double ty, double tz)
    {
        double dx = tx - x, dy = ty - y, dz = tz - z;
        if (dx == 0 && dy == 0 && dz == 0) return 0;
        return -Math.Atan2(dy, Math.Sqrt(dx * dx + dz * dz)) * 180.0 / Math.PI;
    }
}
