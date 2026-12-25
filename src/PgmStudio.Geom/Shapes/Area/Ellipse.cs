namespace PgmStudio.Geom;

/// <summary>An ellipse: a centre, two radii, the turn of its x radius from east toward south, and whether its rim counts.</summary>
/// <param name="CentreX">The x of its centre.</param>
/// <param name="CentreZ">The z of its centre.</param>
/// <param name="RadiusX">How far it reaches along x before the turn.</param>
/// <param name="RadiusZ">How far it reaches along z before the turn.</param>
/// <param name="TurnDegrees">The turn of the x radius from east toward south, in degrees.</param>
/// <param name="Edge">Whether a point on its rim is inside.</param>
public readonly record struct Ellipse(double CentreX, double CentreZ, double RadiusX, double RadiusZ, double TurnDegrees, bool Edge = true)
{
    private readonly double _cosine = Math.Cos(TurnDegrees * Math.PI / 180);
    private readonly double _sine = Math.Sin(TurnDegrees * Math.PI / 180);

    /// <summary>The turn of the x radius from east toward south, in degrees.</summary>
    public double TurnDegrees { get; } = TurnDegrees;

    /// <summary>The circle about a centre: two equal radii and no turn.</summary>
    public static Ellipse Circle(double centreX, double centreZ, double radius, bool edge = true) =>
        new(centreX, centreZ, radius, radius, 0, edge);

    /// <summary>Whether the ellipse holds the point.</summary>
    public bool Contains(double x, double z) =>
        RadiusX == RadiusZ ? Contains(RadiusX, x - CentreX, z - CentreZ, Edge)
        : Edge ? Out(x, z) <= 1 : Out(x, z) < 1;

    /// <summary>How far out a point lies in the ellipse's own radii: 0 at its centre, 1 on its rim.</summary>
    public double Out(double x, double z)
    {
        double fromX = x - CentreX, fromZ = z - CentreZ;
        return double.Hypot((fromX * _cosine + fromZ * _sine) / RadiusX, (fromZ * _cosine - fromX * _sine) / RadiusZ);
    }

    /// <summary>The box round the ellipse as it is turned.</summary>
    public Rectangle Bounds
    {
        get
        {
            double acrossX = double.Hypot(RadiusX * _cosine, RadiusZ * _sine), acrossZ = double.Hypot(RadiusX * _sine, RadiusZ * _cosine);
            return new(CentreX - acrossX, CentreZ - acrossZ, CentreX + acrossX, CentreZ + acrossZ);
        }
    }

    /// <summary>The ellipse after a turn about the centre (<paramref name="cx"/>, <paramref name="cz"/>).</summary>
    public Ellipse Turned(Turn turn, double cx, double cz)
    {
        var (x, z) = turn.About(CentreX, CentreZ, cx, cz);
        var (alongX, alongZ) = turn.Transposes() ? (RadiusZ, RadiusX) : (RadiusX, RadiusZ);
        return new Ellipse(x, z, alongX, alongZ, turn.Reflects() ? -TurnDegrees : TurnDegrees, Edge);
    }

    /// <summary>Whether a circle about the origin holds the point, on the plan or in a section.</summary>
    public static bool Contains(double radius, double across, double up, bool edge = true) =>
        up * up + across * across is var squared && (edge ? squared <= radius * radius : squared < radius * radius);

    /// <summary>The radius of a circle of that <paramref name="area"/>.</summary>
    public static double RadiusOf(double area) => Math.Sqrt(area / Math.PI);

    /// <summary>Half the length of a circle's chord <paramref name="across"/> from the centre.</summary>
    public static double HalfChord(double radius, double across) => Math.Sqrt(radius * radius - across * across);
}
