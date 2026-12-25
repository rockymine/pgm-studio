namespace PgmStudio.Fields.Noise;

/// <summary>Smooth noise at any point of the plan, blended by a quintic fade; one seed gives one value on every machine.</summary>
public static class ValueNoise
{
    private const double Range = 4294967296.0;

    /// <summary>A hashed value in [0, 1) for a lattice point.</summary>
    public static double Hash(int ix, int iz, int seed) => Bits(ix, iz, seed) / Range;

    /// <summary>The 32 bits <see cref="Hash"/> is made of.</summary>
    public static uint Bits(int ix, int iz, int seed)
    {
        unchecked
        {
            var mixed = ix * 374761393 + iz * 668265263 + seed * 2147483647;
            mixed = (mixed ^ (int)((uint)mixed >> 13)) * 1274126177;
            mixed ^= (int)((uint)mixed >> 16);
            return (uint)mixed;
        }
    }

    /// <summary>Smooth noise in [0, 1) with a lattice point every block.</summary>
    public static double Value(double x, double z, int seed)
    {
        var ix = (int)Math.Floor(x);
        var iz = (int)Math.Floor(z);
        var fx = Fade(x - ix);
        var fz = Fade(z - iz);
        return Lerp(Lerp(Hash(ix, iz, seed), Hash(ix + 1, iz, seed), fx),
                    Lerp(Hash(ix, iz + 1, seed), Hash(ix + 1, iz + 1, seed), fx), fz);
    }

    /// <summary>Octaves of noise summed at halving width and weight, in [-1, 1].</summary>
    /// <param name="cell">Width in blocks of the widest features.</param>
    public static double Fractal(double x, double z, double cell, int octaves, int seed)
    {
        double sum = 0, amplitude = 1, total = 0;
        var width = cell > 0 ? cell : 1;
        for (var octave = 0; octave < Math.Max(1, octaves); octave++)
        {
            sum += amplitude * Value(x / width, z / width, unchecked(seed + octave * 101));
            total += amplitude;
            amplitude *= 0.5;
            width = Math.Max(1, width / 2);
        }
        return sum / total * 2 - 1;
    }

    private static double Fade(double fraction) =>
        fraction * fraction * fraction * (fraction * (fraction * 6 - 15) + 10);

    private static double Lerp(double from, double to, double blend) => from + (to - from) * blend;
}
