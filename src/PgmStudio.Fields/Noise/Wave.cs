namespace PgmStudio.Fields.Noise;

/// <summary>A sine wave along a line, its value in [-1, 1].</summary>
public static class Wave
{
    /// <summary>The wave <paramref name="along"/> blocks from its start.</summary>
    /// <param name="length">Blocks from one crest to the next.</param>
    /// <param name="phase">How far the wave is shifted, in radians.</param>
    public static double At(double along, double length, double phase)
    {
        return Math.Sin(2 * Math.PI * along / length + phase);
    }

    /// <summary>One arch over a line: 0 at both ends and 1 in the middle.</summary>
    public static double Arch(double along, double length) => Math.Sin(Math.PI * along / length);

    /// <summary>A hashed phase in radians for one of several waves of a seed.</summary>
    public static double Phase(int seed, int wave)
    {
        var hashed = Math.Sin(seed * 12.9898 + wave * 78.233) * 43758.5453;
        return 2 * Math.PI * (hashed - Math.Floor(hashed));
    }
}
