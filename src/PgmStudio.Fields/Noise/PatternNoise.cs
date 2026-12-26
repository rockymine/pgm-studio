namespace PgmStudio.Fields.Noise;

/// <summary>Smooth noise at whole cells of the plan or a volume, blended by smoothstep, with the lattice hash it is made of.</summary>
public static class PatternNoise
{
    /// <summary>A hash of a lattice point on the plan.</summary>
    public static uint Hash(int x, int z, uint seed)
    {
        unchecked
        {
            uint h = seed + 0x9E3779B9u;
            h ^= (uint)x * 0x85EBCA77u; h = (h << 13) | (h >> 19); h *= 0xC2B2AE3Du;
            h ^= (uint)z * 0x27D4EB2Fu; h = (h << 15) | (h >> 17); h *= 0x165667B1u;
            h ^= h >> 16; return h;
        }
    }

    /// <summary>A hash of a lattice point in a volume.</summary>
    public static uint Hash(int x, int y, int z, uint seed)
    {
        unchecked
        {
            uint h = Hash(x, z, seed);
            h ^= (uint)y * 0x9E3779B1u; h = (h << 11) | (h >> 21); h *= 0x85EBCA77u;
            h ^= h >> 16; return h;
        }
    }

    /// <summary>A hash as a value in [0, 1).</summary>
    public static double Share(uint hash) => (hash & 0xFFFFFF) / (double)0x1000000;

    /// <summary>A hashed value in [0, 1) for a lattice point on the plan.</summary>
    public static double Unit(int x, int z, uint seed) => Share(Hash(x, z, seed));

    /// <summary>A hashed value in [0, 1) for a lattice point in a volume.</summary>
    public static double Unit(int x, int y, int z, uint seed) => Share(Hash(x, y, z, seed));

    /// <summary>Smooth noise in [0, 1) over a volume.</summary>
    /// <param name="scale">Blocks between lattice points on the plan.</param>
    /// <param name="rise">Blocks between lattice points up the height.</param>
    public static double Value(int x, int y, int z, uint seed, int scale, int rise)
    {
        int sc = Math.Max(1, scale), sr = Math.Max(1, rise);
        double fx = (double)x / sc, fy = (double)y / sr, fz = (double)z / sc;
        int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy), z0 = (int)Math.Floor(fz);
        double sx = Smooth(fx - x0), sy = Smooth(fy - y0), sz = Smooth(fz - z0);

        double Corner(int dy) =>
            Lerp(Lerp(Unit(x0, y0 + dy, z0, seed), Unit(x0 + 1, y0 + dy, z0, seed), sx),
                 Lerp(Unit(x0, y0 + dy, z0 + 1, seed), Unit(x0 + 1, y0 + dy, z0 + 1, seed), sx), sz);

        return Lerp(Corner(0), Corner(1), sy);
    }

    private static double Smooth(double t) => t * t * (3 - 2 * t);
    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    /// <summary>Smooth noise in [0, 1) over the plan.</summary>
    /// <param name="scale">Blocks between lattice points.</param>
    public static double Value(int x, int z, uint seed, int scale)
    {
        double fx = (double)x / scale, fz = (double)z / scale;
        int x0 = (int)Math.Floor(fx), z0 = (int)Math.Floor(fz);
        double tx = fx - x0, tz = fz - z0;
        double v00 = Unit(x0, z0, seed), v10 = Unit(x0 + 1, z0, seed), v01 = Unit(x0, z0 + 1, seed), v11 = Unit(x0 + 1, z0 + 1, seed);
        double sx = tx * tx * (3 - 2 * tx), sz = tz * tz * (3 - 2 * tz);
        double a = v00 + (v10 - v00) * sx, b = v01 + (v11 - v01) * sx;
        return a + (b - a) * sz;
    }

    /// <summary>Octaves of noise summed at halving scale and weight, in [0, 1); more octaves crowd it to the middle.</summary>
    public static double Fbm(int x, int z, uint seed, int scale, int octaves)
    {
        double sum = 0, amp = 1, norm = 0; int sc = Math.Max(1, scale);
        for (var o = 0; o < Math.Max(1, octaves); o++)
        {
            sum += amp * Value(x, z, seed + (uint)o * 7919u, sc);
            norm += amp; amp *= 0.5; sc = Math.Max(1, sc / 2);
        }
        return norm > 0 ? sum / norm : 0;
    }

    /// <summary>How each octave is bent: Plain is unbent, Billow creases at the midpoint, Ridge sharpens the creases into veins.</summary>
    public enum NoiseShape { Plain, Billow, Ridge }

    private static (double Mean, double Deviation) OctaveStats(NoiseShape shape, bool volume) => (shape, volume) switch
    {
        (NoiseShape.Billow, false) => (0.3639, 0.2373),
        (NoiseShape.Ridge, false) => (0.4609, 0.2836),
        (NoiseShape.Billow, true) => (0.3061, 0.2136),
        (NoiseShape.Ridge, true) => (0.5271, 0.2735),
        (_, true) => (0.4996, 0.1866),
        _ => (0.5114, 0.2169),
    };

    private const double FieldSpread = 0.21;

    /// <summary>Octaves of bent noise over the plan in [0, 1), spread equally wide at every octave count.</summary>
    public static double Field(int x, int z, uint seed, int scale, int octaves, NoiseShape shape)
        => Field(x, 0, z, seed, scale, 0, octaves, shape);

    /// <summary>Octaves of bent noise over a volume in [0, 1).</summary>
    /// <param name="rise">Blocks between lattice points up the height; 0 ignores the height.</param>
    public static double Field(int x, int y, int z, uint seed, int scale, int rise, int octaves, NoiseShape shape)
    {
        var (mean, deviation) = OctaveStats(shape, rise > 0);
        double sum = 0, amp = 1, square = 0;
        int sc = Math.Max(1, scale), sr = Math.Max(1, rise);
        for (var o = 0; o < Math.Max(1, octaves); o++)
        {
            var octave = rise > 0
                ? Value(x, y, z, seed + (uint)o * 7919u, sc, sr)
                : Value(x, z, seed + (uint)o * 7919u, sc);
            sum += amp * (Shape(octave, shape) - mean);
            square += amp * amp; amp *= 0.5; sc = Math.Max(1, sc / 2); sr = Math.Max(1, sr / 2);
        }
        if (square <= 0) return 0.5;
        double normalised = 0.5 + sum / (Math.Sqrt(square) * deviation) * FieldSpread;
        return Math.Clamp(normalised, 0, 0.9999999);
    }

    private static double Shape(double value, NoiseShape shape) => shape switch
    {
        NoiseShape.Billow => Math.Abs(2 * value - 1),
        NoiseShape.Ridge => (1 - Math.Abs(2 * value - 1)) * (1 - Math.Abs(2 * value - 1)),
        _ => value,
    };
}
