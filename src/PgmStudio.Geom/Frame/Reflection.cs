namespace PgmStudio.Geom;

/// <summary>The mirror image across an upright plane facing any way, as a PGM mirror region states one.</summary>
public static class Reflection
{
    /// <summary>A point across the plane through (ox, oz) whose normal is (nx, nz); a zero normal leaves it.</summary>
    public static (double X, double Z) Point(double px, double pz, double nx, double nz, double ox, double oz)
    {
        var n2 = nx * nx + nz * nz;
        if (n2 == 0) return (px, pz);
        var d = 2.0 * ((px - ox) * nx + (pz - oz) * nz) / n2;
        return (px - nx * d, pz - nz * d);
    }
}
