namespace PgmStudio.Fields.Noise;

/// <summary>How an edge wanders off the line it is drawn on.</summary>
/// <param name="Share">The most it moves, a share of its distance from the middle.</param>
/// <param name="Cell">The width in blocks of its widest feature.</param>
/// <param name="Octaves">How many sizes of feature are summed.</param>
/// <param name="Inward">Whether it only draws the edge in.</param>
/// <param name="Whole">Whether it is read from the pattern noise, at whole numbers.</param>
public readonly record struct Roughness(double Share, double Cell, int Octaves = 1, bool Inward = false, bool Whole = false)
{
    /// <summary>How far the edge moves at a place, between minus and plus <see cref="Share"/>.</summary>
    /// <param name="x">The place, or the blocks along a line.</param>
    /// <param name="z">The place, or the row of a line's side.</param>
    /// <param name="seed">What the noise is drawn from.</param>
    public double At(double x, double z, int seed)
    {
        var noise = Whole
            ? 2 * PatternNoise.Value((int)Math.Floor(x), (int)Math.Floor(z), unchecked((uint)seed), (int)Cell) - 1
            : ValueNoise.Fractal(x, z, Cell, Octaves, seed);
        return Share * (Inward ? 0.5 + 0.5 * noise : noise);
    }

    /// <summary>A distance from the middle as the moved edge reads it.</summary>
    public double Moved(double distance, double x, double z, int seed) => distance * (1 + At(x, z, seed));
}
