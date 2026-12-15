namespace PgmStudio.Geom;

/// <summary>The convex forms a <see cref="Solid"/> takes.</summary>
public enum SolidForm
{
    /// <summary>A cuboid: <c>Width</c> across, <c>Height</c> up and <c>Length</c> along.</summary>
    Box,

    /// <summary>An upright cylinder, elliptical where <c>Width</c> and <c>Length</c> differ.</summary>
    Cylinder,

    /// <summary>An ellipsoid with the three semi-axes; a sphere where they agree.</summary>
    Sphere,
}

/// <summary>A convex body in the block grid, turned about the vertical, tilted about its width axis and set on a floor.</summary>
public sealed record Solid(
    SolidForm Form, double CentreX, double CentreZ, double Width, double Height, double Length,
    double Turn = 0, double Tilt = 0, double Floor = 0, double Sunk = 0)
{
    private const double Edge = 1e-9;

    /// <summary>The ceiling above which no run is searched, matching the world's own height.</summary>
    private const int SearchCeiling = 320;

    private double HalfWidth => Width / 2;
    private double HalfLength => Length / 2;
    private double HalfHeight => Height / 2;

    /// <summary>Whether the body has any volume.</summary>
    public bool IsEmpty => Width <= 0 || Length <= 0 || Height <= 0;

    /// <summary>The vertical place of the frame's origin: the body's lowest point stands on
    /// <see cref="Floor"/> less <see cref="Sunk"/>.</summary>
    private double OriginY => Floor - Sunk + Reach(0, -1, 0);

    /// <summary>The lowest y the body reaches.</summary>
    public double Lowest => OriginY - Reach(0, -1, 0);

    /// <summary>The highest y the body reaches.</summary>
    public double Highest => OriginY + Reach(0, 1, 0);

    /// <summary>The plan box the body fits in.</summary>
    public PgmRectangle PlanBounds()
        => new(CentreX - Reach(-1, 0, 0), CentreZ - Reach(0, 0, -1), CentreX + Reach(1, 0, 0), CentreZ + Reach(0, 0, 1));

    /// <summary>Every run of solid blocks, as the blocks <c>[Floor, Top)</c> at <c>(X, Z)</c>, column by
    /// column and lowest run first within a column. A run below the world's floor is cut at it, and one that
    /// ends there is dropped.</summary>
    public IEnumerable<(int X, int Z, int Floor, int Top)> Columns()
    {
        if (IsEmpty) yield break;
        var (minX, minZ, maxX, maxZ) = PlanBounds();
        int x0 = (int)Math.Floor(minX), x1 = (int)Math.Ceiling(maxX) - 1;
        int z0 = (int)Math.Floor(minZ), z1 = (int)Math.Ceiling(maxZ) - 1;
        int y0 = Math.Max(0, (int)Math.Floor(Lowest)), y1 = Math.Min(SearchCeiling, (int)Math.Ceiling(Highest) - 1);
        if (y1 < y0) yield break;

        var (cosTurn, sinTurn) = Trig(Turn);
        var (cosTilt, sinTilt) = Trig(Tilt);
        var originY = OriginY;
        for (var x = x0; x <= x1; x++)
        for (var z = z0; z <= z1; z++)
        {
            double dx = x + 0.5 - CentreX, dz = z + 0.5 - CentreZ;
            double across = dx * cosTurn + dz * sinTurn, along = -dx * sinTurn + dz * cosTurn;
            var start = -1;
            for (var y = y0; y <= y1 + 1; y++)
            {
                var inside = y <= y1 && Holds(across, along, y + 0.5 - originY, cosTilt, sinTilt);
                if (inside && start < 0) start = y;
                else if (!inside && start >= 0)
                {
                    yield return (x, z, start, y);
                    start = -1;
                }
            }
        }
    }

    // A world point in the turned frame (across, along) and the height over the origin, brought into the
    // body's own frame by undoing the tilt, then asked of the form.
    private bool Holds(double across, double along, double up, double cosTilt, double sinTilt)
    {
        var height = up * cosTilt - along * sinTilt;
        var length = up * sinTilt + along * cosTilt;
        double a = HalfWidth, b = HalfHeight, c = HalfLength;
        switch (Form)
        {
            case SolidForm.Box:
                return Math.Abs(across) <= a + Edge && Math.Abs(height) <= b + Edge && Math.Abs(length) <= c + Edge;
            case SolidForm.Cylinder:
                return Math.Abs(height) <= b + Edge && Sq(across / a) + Sq(length / c) <= 1 + Edge;
            default:
                return Sq(across / a) + Sq(height / b) + Sq(length / c) <= 1 + Edge;
        }
    }

    // How far the body reaches from the frame's origin in a world direction: the support function of the form
    // in the body's own frame, for the direction brought into it.
    private double Reach(double dirX, double dirY, double dirZ)
    {
        var (cosTurn, sinTurn) = Trig(Turn);
        var (cosTilt, sinTilt) = Trig(Tilt);
        double across = dirX * cosTurn + dirZ * sinTurn, along = -dirX * sinTurn + dirZ * cosTurn;
        double u = across, w = dirY * cosTilt - along * sinTilt, v = dirY * sinTilt + along * cosTilt;
        double a = HalfWidth, b = HalfHeight, c = HalfLength;
        switch (Form)
        {
            case SolidForm.Box:
                return Math.Abs(u) * a + Math.Abs(w) * b + Math.Abs(v) * c;
            case SolidForm.Cylinder:
                return Math.Abs(w) * b + Math.Sqrt(Sq(u * a) + Sq(v * c));
            default:
                return Math.Sqrt(Sq(u * a) + Sq(w * b) + Sq(v * c));
        }
    }

    // Exact at the quarter turns, so a body turned 90 degrees swaps its width and length with no rounding to
    // tip a block centre off an edge.
    private static (double Cos, double Sin) Trig(double degrees)
    {
        var turned = ((degrees % 360) + 360) % 360;
        return turned switch
        {
            0 => (1, 0),
            90 => (0, 1),
            180 => (-1, 0),
            270 => (0, -1),
            _ => (Math.Cos(turned * Math.PI / 180), Math.Sin(turned * Math.PI / 180)),
        };
    }

    private static double Sq(double value) => value * value;
}
