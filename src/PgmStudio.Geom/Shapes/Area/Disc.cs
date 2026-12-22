namespace PgmStudio.Geom;

/// <summary>Questions of a disc about the origin.</summary>
public static class Disc
{
    /// <summary>Whether the disc holds the point, its edge included.</summary>
    public static bool Holds(double radius, double across, double up) => up * up + across * across <= radius * radius;

    /// <summary>Half the length of the chord <paramref name="across"/> from the centre.</summary>
    public static double HalfChord(double radius, double across) => Math.Sqrt(radius * radius - across * across);
}
