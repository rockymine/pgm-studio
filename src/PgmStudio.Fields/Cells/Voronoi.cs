using PgmStudio.Fields.Noise;

namespace PgmStudio.Fields.Cells;

/// <summary>Cells around one jittered site per grid square; every point belongs to the nearest site.</summary>
public static class Voronoi
{
    private const uint ZitterSalt = 0x9E3779B9u;
    private const uint YitterSalt = 0x7FEB352Du;

    /// <summary>The grid square of the site nearest to a point of the plan, which names its cell.</summary>
    /// <param name="jitter">Share of the square a site may wander, 0 to 1.</param>
    public static (int Gx, int Gz) NearestSite(int x, int z, uint seed, int cellSize, double jitter = 1)
    {
        var (_, _, gx, gz) = NearestTwo(x, z, seed, cellSize, jitter);
        return (gx, gz);
    }

    /// <summary>The grid box of the site nearest to a point in a volume.</summary>
    /// <param name="rise">Height of a grid box in blocks.</param>
    public static (int Gx, int Gy, int Gz) NearestSite(int x, int y, int z, uint seed, int cellSize, int rise, double jitter = 1)
    {
        var (_, _, gx, gy, gz) = NearestTwo(x, y, z, seed, cellSize, rise, jitter);
        return (gx, gy, gz);
    }

    /// <summary>The distances to the two nearest sites; their gap is zero on a cell boundary.</summary>
    /// <param name="jitter">Share of the square a site may wander, 0 to 1.</param>
    public static (double D1, double D2, int Gx, int Gz) NearestTwo(int x, int z, uint seed, int cellSize, double jitter = 1)
    {
        int size = Math.Max(1, cellSize);
        double spread = Math.Clamp(jitter, 0, 1);
        int gx = (int)Math.Floor((double)x / size), gz = (int)Math.Floor((double)z / size);
        long best = long.MaxValue, second = long.MaxValue;
        int bestGx = gx, bestGz = gz;
        for (var dgz = -1; dgz <= 1; dgz++)
        for (var dgx = -1; dgx <= 1; dgx++)
        {
            int cgx = gx + dgx, cgz = gz + dgz;
            int sx = cgx * size + (int)((0.5 + (PatternNoise.Unit(cgx, cgz, seed) - 0.5) * spread) * size);
            int sz = cgz * size + (int)((0.5 + (PatternNoise.Unit(cgx, cgz, seed ^ ZitterSalt) - 0.5) * spread) * size);
            long ddx = x - sx, ddz = z - sz, d = ddx * ddx + ddz * ddz;
            if (d < best) { second = best; best = d; bestGx = cgx; bestGz = cgz; }
            else if (d < second) second = d;
        }
        return (Math.Sqrt(best), Math.Sqrt(second), bestGx, bestGz);
    }

    /// <summary>The distances to the two nearest sites in a volume, height measured in boxes.</summary>
    /// <param name="rise">Height of a grid box in blocks.</param>
    public static (double D1, double D2, int Gx, int Gy, int Gz) NearestTwo(
        int x, int y, int z, uint seed, int cellSize, int rise, double jitter = 1)
    {
        int size = Math.Max(1, cellSize), height = Math.Max(1, rise);
        double spread = Math.Clamp(jitter, 0, 1);
        int gx = (int)Math.Floor((double)x / size), gy = (int)Math.Floor((double)y / height),
            gz = (int)Math.Floor((double)z / size);
        long best = long.MaxValue, second = long.MaxValue;
        int bestGx = gx, bestGy = gy, bestGz = gz;
        for (var dgy = -1; dgy <= 1; dgy++)
        for (var dgz = -1; dgz <= 1; dgz++)
        for (var dgx = -1; dgx <= 1; dgx++)
        {
            int cgx = gx + dgx, cgy = gy + dgy, cgz = gz + dgz;
            int sx = cgx * size + (int)((0.5 + (PatternNoise.Unit(cgx, cgy, cgz, seed) - 0.5) * spread) * size);
            int sy = cgy * height + (int)((0.5 + (PatternNoise.Unit(cgx, cgy, cgz, seed ^ YitterSalt) - 0.5) * spread) * height);
            int sz = cgz * size + (int)((0.5 + (PatternNoise.Unit(cgx, cgy, cgz, seed ^ ZitterSalt) - 0.5) * spread) * size);
            long ddx = x - sx, ddy = y - sy, ddz = z - sz;
            double stretch = (double)size / height;
            long scaled = (long)Math.Round(ddy * stretch);
            long d = ddx * ddx + scaled * scaled + ddz * ddz;
            if (d < best) { second = best; best = d; bestGx = cgx; bestGy = cgy; bestGz = cgz; }
            else if (d < second) second = d;
        }
        return (Math.Sqrt(best), Math.Sqrt(second), bestGx, bestGy, bestGz);
    }
}
