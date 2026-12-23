using PgmStudio.Fields.Noise;
using PgmStudio.Geom;

namespace PgmStudio.Build.Brushes;

/// <summary>The blob brush: ellipsoids joined into one body, its rim ragged by a seed.</summary>
public static class Blob
{
    /// <summary>The <see cref="Ellipsoid.Quadric"/> past which a block belongs to the rim.</summary>
    public const double Rim = 0.72;

    private const double Ragged = 0.35;

    /// <summary>The blocks of a blob with the lobe nearest to each, part of the rim left open over course 0.</summary>
    public static List<(int X, int Y, int Z, bool OnRim, int Lobe)> Blocks(IReadOnlyList<Ellipsoid> lobes, uint seed) =>
        [.. Ellipsoid.Blocks(lobes)
            .Where(block => block.Y == 0 || block.Quadric <= Rim || PatternNoise.Unit(block.X, block.Y, block.Z, seed) >= Ragged)
            .Select(block => (block.X, block.Y, block.Z, block.Quadric > Rim, block.Body))];
}
