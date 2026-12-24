using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Lay;

/// <summary>
/// Where the rock of a floating layer ends under each of its columns: the column's top less a depth that grows
/// with the straight distance from the footprint's edge, except beside a sheer side, where the depth starts at
/// <see cref="SheerEdge"/> and grows at <see cref="SheerTaper"/>. The shallower of the two applies, so a cell
/// near both reads the nearer.
/// </summary>
public static class Underside
{
    /// <summary>Blocks of rock under the top at a sheer side's rim.</summary>
    public const double SheerEdge = 26;

    /// <summary>Extra blocks of depth per block inward from a sheer side.</summary>
    public const double SheerTaper = 1.2;

    /// <summary>Blocks of air an underside may leave over the ground below before it rests on that ground
    /// instead.</summary>
    public const int Clear = 4;

    /// <summary>The width of the noise's features, in blocks.</summary>
    private const double NoiseCell = 12;

    private const int NoiseOctaves = 2;

    /// <summary>The lowest block course each column under <paramref name="tops"/> may stand on, never below 1.</summary>
    public static Dictionary<Column, int> Floors(
        IReadOnlyDictionary<Column, int> tops, IReadOnlySet<Column> sheerSide,
        UndersideSpec spec, Fold fold)
    {
        var floors = new Dictionary<Column, int>(tops.Count);
        if (tops.Count == 0) return floors;

        // The sources are the air cells that touch the footprint, which is where the nearest air always is;
        // the one-cell margin holds the ones off the bounding box.
        var grid = ColumnRect.Around(tops.Keys).Grown(1);
        int minX = grid.MinX, minZ = grid.MinZ, width = grid.Width, depth = grid.Depth;
        var openAir = new bool[width * depth];
        var sheerAir = new bool[width * depth];
        for (var cell = 0; cell < openAir.Length; cell++)
        {
            var at = (X: minX + cell % width, Z: minZ + cell / width);
            if (tops.ContainsKey(at)) continue;
            var touches = tops.ContainsKey((at.X + 1, at.Z)) || tops.ContainsKey((at.X - 1, at.Z))
                          || tops.ContainsKey((at.X, at.Z + 1)) || tops.ContainsKey((at.X, at.Z - 1));
            if (!touches) continue;
            if (sheerSide.Contains(at)) sheerAir[cell] = true;
            else openAir[cell] = true;
        }
        var fromOpen = DistanceTransform.ToNearest(openAir, width, depth);
        var fromSheer = DistanceTransform.ToNearest(sheerAir, width, depth);

        foreach (var (cell, top) in tops)
        {
            var index = (cell.Z - minZ) * width + (cell.X - minX);
            var plain = Math.Max(0, spec.Edge) + Math.Max(0, spec.Taper) * (fromOpen[index] - 1);
            var thickness = Math.Min(plain, SheerEdge + SheerTaper * (fromSheer[index] - 1));
            if (spec.Rough > 0)
            {
                var (noiseX, noiseZ) = fold.Canonical(cell.X + 0.5, cell.Z + 0.5);
                thickness += spec.Rough * ValueNoise.Fractal(noiseX, noiseZ, NoiseCell, NoiseOctaves, spec.Seed);
            }
            var hang = Math.Max(1, (int)Math.Round(thickness, MidpointRounding.AwayFromZero));
            floors[cell] = Math.Max(1, top - hang);
        }
        return floors;
    }

    /// <summary>Whether an underside whose lowest course is <paramref name="floor"/> comes within
    /// <see cref="Clear"/> blocks of ground whose top is <paramref name="groundTop"/>, and so rests on it.</summary>
    public static bool Rests(int floor, int groundTop) => floor - groundTop < Clear;
}
