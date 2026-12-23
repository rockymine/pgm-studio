namespace PgmStudio.Geom;

/// <summary>An ellipsoid with a centre and three radii along the axes.</summary>
public readonly record struct Ellipsoid(Vec3 Centre, Vec3 Radii)
{
    private const double SmallestRadius = 0.01;

    /// <summary>How far out a point stands, squared: 0 at the centre and 1 on the surface.</summary>
    public double Quadric(Vec3 point)
    {
        var from = point - Centre;
        return Square(from.X / Math.Max(SmallestRadius, Radii.X))
             + Square(from.Y / Math.Max(SmallestRadius, Radii.Y))
             + Square(from.Z / Math.Max(SmallestRadius, Radii.Z));
    }

    /// <summary>Every block from course 0 up an ellipsoid holds, with its smallest <see cref="Quadric"/> and the body giving it.</summary>
    public static IEnumerable<(int X, int Y, int Z, double Quadric, int Body)> Blocks(IReadOnlyList<Ellipsoid> bodies)
    {
        if (bodies.Count == 0) yield break;
        var (low, high) = (bodies.Select(body => body.Centre - body.Radii).ToList(), bodies.Select(body => body.Centre + body.Radii).ToList());
        var (minX, minZ) = Column.Holding(low.Min(point => point.X), low.Min(point => point.Z));
        for (var y = 0; y <= (int)Math.Ceiling(high.Max(point => point.Y)); y++)
            for (var z = minZ; z <= (int)Math.Ceiling(high.Max(point => point.Z)); z++)
                for (var x = minX; x <= (int)Math.Ceiling(high.Max(point => point.X)); x++)
                {
                    var (body, quadric) = bodies.Select(body => body.Quadric(new Vec3(x, y, z))).Index().MinBy(at => at.Item);
                    if (quadric <= 1) yield return (x, y, z, quadric, body);
                }
    }

    private static double Square(double value) => value * value;
}
