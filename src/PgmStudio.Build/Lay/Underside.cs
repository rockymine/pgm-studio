using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Lay;

/// <summary>Where the rock of a floating layer ends under each of its columns, deeper the farther the column lies from the rim.</summary>
public static class Underside
{
    /// <summary>Blocks of rock under the top at a sheer side's rim.</summary>
    public const double SheerEdge = 26;

    /// <summary>Extra blocks of depth per block inward from a sheer side.</summary>
    public const double SheerTaper = 1.2;

    /// <summary>The least blocks of air an underside keeps over the ground below.</summary>
    public const int Clear = 4;

    private const double NoiseCell = 12;

    private const int NoiseOctaves = 2;

    /// <summary>The lowest block course each column under <paramref name="tops"/> may stand on, never below 1.</summary>
    public static Dictionary<Column, int> Floors(
        IReadOnlyDictionary<Column, int> tops, IReadOnlySet<Column> sheerSide,
        UndersideSpec spec, Fold fold)
    {
        var floors = new Dictionary<Column, int>(tops.Count);
        if (tops.Count == 0) return floors;

        var held = Columns.Of(tops.Keys);
        var air = held.Grown(1).Except(held);
        var grid = held.Bounds.Grown(1);
        var fromOpen = DistanceTransform.ToNearest(grid, cell => air.Contains(cell) && !sheerSide.Contains(cell));
        var fromSheer = DistanceTransform.ToNearest(grid, cell => air.Contains(cell) && sheerSide.Contains(cell));

        foreach (var (cell, top) in tops)
        {
            var index = grid.IndexOf(cell);
            var plain = Math.Max(0, spec.Edge) + Math.Max(0, spec.Taper) * (fromOpen[index] - 1);
            var thickness = Math.Min(plain, SheerEdge + SheerTaper * (fromSheer[index] - 1));
            if (spec.Rough > 0)
            {
                var centre = cell.Centre;
                var (noiseX, noiseZ) = fold.Canonical(centre[0], centre[1]);
                thickness += spec.Rough * ValueNoise.Fractal(noiseX, noiseZ, NoiseCell, NoiseOctaves, spec.Seed);
            }
            var hang = Math.Max(1, (int)Math.Round(thickness, MidpointRounding.AwayFromZero));
            floors[cell] = Math.Max(1, top - hang);
        }
        return floors;
    }

    /// <summary>Whether an underside lies less than <see cref="Clear"/> blocks over ground, and so rests on it.</summary>
    public static bool Rests(int floor, int groundTop) => floor - groundTop < Clear;
}
