namespace PgmStudio.Geom;

/// <summary>A disc on the plan.</summary>
/// <param name="CentreX">The x of its centre.</param>
/// <param name="CentreZ">The z of its centre.</param>
/// <param name="Radius">How far it reaches.</param>
/// <param name="Edge">Whether a point on its edge is inside.</param>
public readonly record struct Disc(double CentreX, double CentreZ, double Radius, bool Edge = true)
{
    /// <summary>Whether the disc holds the point.</summary>
    public bool HoldsPoint(double x, double z) => Holds(Radius, x - CentreX, z - CentreZ, Edge);

    /// <summary>Whether the disc about the origin holds the point, its edge included unless <paramref name="edge"/> is false.</summary>
    public static bool Holds(double radius, double across, double up, bool edge = true) =>
        up * up + across * across is var squared && (edge ? squared <= radius * radius : squared < radius * radius);

    /// <summary>The radius of a disc of that <paramref name="area"/>.</summary>
    public static double RadiusOf(double area) => Math.Sqrt(area / Math.PI);

    /// <summary>Half the length of the chord <paramref name="across"/> from the centre.</summary>
    public static double HalfChord(double radius, double across) => Math.Sqrt(radius * radius - across * across);
}
