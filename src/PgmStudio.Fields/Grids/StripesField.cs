namespace PgmStudio.Fields.Grids;

/// <summary>Where a place lies across one stripe period, the same at every height.</summary>
/// <param name="Period">The width of a stripe and its gap in blocks.</param>
/// <param name="Angle">Turn in degrees; 0 runs along z.</param>
public readonly record struct StripesField(int Period, int Angle)
{
    /// <summary>The place in its period, in [0, 1).</summary>
    public double At(int x, int y, int z)
    {
        var radians = Angle * Math.PI / 180;
        var across = Math.Round(x * Math.Cos(radians) + z * Math.Sin(radians), 6) / Math.Max(1, Period);
        return across - Math.Floor(across);
    }
}
