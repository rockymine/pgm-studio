using PgmStudio.Fields.Noise;

namespace PgmStudio.Fields.Cells;

/// <summary>One draw for each cell, the same at every place of the cell.</summary>
/// <param name="Seed">What the cells and their draws come from.</param>
/// <param name="CellSize">Its width in blocks.</param>
/// <param name="Jitter">0 for squares to 100.</param>
/// <param name="Warp">How many blocks the edge of a cell wanders.</param>
/// <param name="Rise">Its height, or 0 for one at every height.</param>
public readonly record struct CellField(uint Seed, int CellSize, int Jitter, int Warp, int Rise = 0)
{
    private const uint WarpX = 0x68BC21EBu;
    private const uint WarpZ = 0x02E5BE93u;
    private const uint WarpY = 0x1B56C4E9u;

    /// <summary>The draw of the cell a place lies in, in [0, 1).</summary>
    public double At(int x, int y, int z) => PatternNoise.Share(Draw(x, y, z));

    /// <summary>The draw of the cell a place lies in, as a whole number.</summary>
    public uint Draw(int x, int y, int z) => Rise > 0 ? InVolume(x, y, z) : OnPlan(x, z);

    private uint OnPlan(int x, int z)
    {
        var (atX, atZ) = (x, z);
        if (Warp > 0)
        {
            var period = Math.Max(2, CellSize);
            atX += Displace(PatternNoise.Value(x, z, Seed ^ WarpX, period));
            atZ += Displace(PatternNoise.Value(x, z, Seed ^ WarpZ, period));
        }
        var (gx, gz) = Voronoi.NearestSite(atX, atZ, Seed, CellSize, Spread);
        return PatternNoise.Hash(gx, gz, Seed);
    }

    private uint InVolume(int x, int y, int z)
    {
        var (atX, atY, atZ) = (x, y, z);
        if (Warp > 0)
        {
            var (period, lift) = (Math.Max(2, CellSize), Math.Max(2, Rise));
            atX += Displace(PatternNoise.Value(x, y, z, Seed ^ WarpX, period, lift));
            atY += Displace(PatternNoise.Value(x, y, z, Seed ^ WarpY, period, lift));
            atZ += Displace(PatternNoise.Value(x, y, z, Seed ^ WarpZ, period, lift));
        }
        var (gx, gy, gz) = Voronoi.NearestSite(atX, atY, atZ, Seed, CellSize, Rise, Spread);
        return PatternNoise.Hash(gx, gy, gz, Seed);
    }

    private double Spread => Math.Clamp(Jitter, 0, 100) / 100.0;

    private int Displace(double unit) => (int)Math.Round((unit - 0.5) * 2 * Warp);
}
