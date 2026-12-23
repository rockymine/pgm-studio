namespace PgmStudio.Geom;

/// <summary>A move by any distance, as a PGM translate region states one.</summary>
/// <param name="ByX">How far along x.</param>
/// <param name="ByZ">How far along z.</param>
public readonly record struct Translation(double ByX, double ByZ)
{
    /// <summary>The point the move carries onto this one.</summary>
    public (double X, double Z) Source(double x, double z) => (x - ByX, z - ByZ);
}
