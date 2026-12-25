namespace PgmStudio.Geom;

/// <summary>How a body lies on ground that rises evenly, its rise stated in blocks per block along x and z.</summary>
public static class BodyOnSlope
{
    private const double Level = 0.05;

    /// <summary>The point swung to face uphill and tipped by the ground's angle.</summary>
    /// <param name="point">A point of the body, about its own centre.</param>
    /// <param name="rise">How far the ground rises per block along x and z.</param>
    /// <param name="steepest">The most degrees a body is tipped.</param>
    public static Vec3 Laid(Vec3 point, (double X, double Z) rise, double steepest)
    {
        var gradient = Math.Sqrt(rise.X * rise.X + rise.Z * rise.Z);
        if (gradient < Level) return point;
        var pitch = Math.Min(Math.Atan(gradient), steepest * Math.PI / 180);
        var (cosPitch, sinPitch) = (Math.Cos(pitch), Math.Sin(pitch));
        var (uphillX, uphillZ) = (rise.X / gradient, rise.Z / gradient);
        var (along, up) = (point.X * cosPitch - point.Y * sinPitch, point.Y * cosPitch + point.X * sinPitch);
        return new Vec3(along * uphillX - point.Z * uphillZ, up, point.Z * uphillX + along * uphillZ);
    }

    /// <summary>The course the ground stands at in a column, course 0 at the origin.</summary>
    public static int Course((double X, double Z) rise, int x, int z) => (int)Math.Round(rise.X * x + rise.Z * z);
}
