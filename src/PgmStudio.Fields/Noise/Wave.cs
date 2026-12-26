namespace PgmStudio.Fields.Noise;

/// <summary>Sine shapes along a line.</summary>
public static class Wave
{
    /// <summary>One arch over a line: 0 at both ends and 1 in the middle.</summary>
    public static double Arch(double along, double length) => Math.Sin(Math.PI * along / length);
}
