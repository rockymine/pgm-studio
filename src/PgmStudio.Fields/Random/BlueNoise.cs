using PgmStudio.Fields.Noise;

namespace PgmStudio.Fields.Random;

/// <summary>Evenly spaced scatter: a cell is a site where its hash beats every cell within a radius.</summary>
public static class BlueNoise
{
    /// <summary>Whether a cell is a site; cells with equal hashes are none.</summary>
    public static bool IsSite(int x, int z, uint seed, int radius)
    {
        if (radius < 1) return true;
        var self = PatternNoise.Unit(x, z, seed);
        for (var dz = -radius; dz <= radius; dz++)
        for (var dx = -radius; dx <= radius; dx++)
        {
            if (dx == 0 && dz == 0) continue;
            if (dx * dx + dz * dz > radius * radius) continue;
            if (PatternNoise.Unit(x + dx, z + dz, seed) >= self) return false;
        }
        return true;
    }

    /// <summary>The sites among the cells, in order.</summary>
    /// <param name="representativeOf">The cell asked in place of each cell, so symmetric images agree.</param>
    public static IEnumerable<(int X, int Z)> Sites(
        IEnumerable<(int X, int Z)> cells, uint seed, int radius, Func<int, int, (int X, int Z)>? representativeOf = null)
    {
        foreach (var (x, z) in cells)
        {
            var (rx, rz) = representativeOf is null ? (x, z) : representativeOf(x, z);
            if (IsSite(rx, rz, seed, radius)) yield return (x, z);
        }
    }
}
