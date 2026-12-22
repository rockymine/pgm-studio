namespace PgmStudio.Fields.Random;

/// <summary>A sequence of seeded numbers (SplitMix64); one seed always gives the same sequence.</summary>
public sealed class Rng(long seed)
{
    private ulong _s = (ulong)seed * 0x9E3779B97F4A7C15UL + 0x123456789UL;

    /// <summary>The next 64 random bits.</summary>
    public ulong NextULong()
    {
        _s += 0x9E3779B97F4A7C15UL;
        var z = _s;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>The next number in [0, 1).</summary>
    public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

    /// <summary>The next number in [lo, hi).</summary>
    public double Range(double lo, double hi) => lo + (hi - lo) * NextDouble();

    /// <summary>The next whole number in [loInclusive, hiExclusive); an empty range gives its low end.</summary>
    public int Int(int loInclusive, int hiExclusive) =>
        hiExclusive <= loInclusive ? loInclusive : loInclusive + (int)(NextULong() % (ulong)(hiExclusive - loInclusive));

    /// <summary>True with probability p.</summary>
    public bool Chance(double p) => NextDouble() < p;
}
