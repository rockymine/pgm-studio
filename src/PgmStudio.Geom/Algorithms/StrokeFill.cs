using PgmStudio.Fields.Noise;

namespace PgmStudio.Geom.Algorithms;

/// <summary>How a stroke fills the ground under it. Every one is the same distance field with a different
/// gate, which is the argument for one type rather than six.</summary>
public enum StrokeStyle
{
    /// <summary>The whole band, one width the whole way — a clean utility road.</summary>
    Solid,
    /// <summary>The band, thinned by a per-cell dice — gravel scattered along a trail rather than a road.</summary>
    Worn,
    /// <summary>The band with its width wandered by a noise field, so the outline is organic, not ruled.</summary>
    Rough,
    /// <summary>Discs at intervals along the stroke's arc, with gaps between them — stones across a void.</summary>
    Stones,
    /// <summary>The band with its width varied along the arc: fat in the middle, thin at the ends.</summary>
    Tapered,
}

/// <summary>One cell a stroke claims. What is laid on it is the caller's material, resolved at the cell —
/// a fill decides the shape of the band and nothing about its finish.</summary>
public readonly record struct StrokeCell(int X, int Z);

/// <summary>The cells a stroke paves: the cells of its line (<see cref="Shape.Hits"/>), less those its style's gate
/// leaves bare.</summary>
public static class StrokeFill
{
    private const double StoneGap = 1.9;         // stone spacing as a multiple of the stone's own width

    /// <summary>The cells the stroke through <paramref name="points"/> paves; a worn one keeps <paramref name="coverage"/> of its band.</summary>
    public static IEnumerable<StrokeCell> Cells(
        IReadOnlyList<double[]> points, double radius, StrokeStyle style, double coverage, uint seed,
        double wander = 0, int? wanderLength = null, LineEnds ends = LineEnds.Square)
    {
        var centerline = Centerline.Of(points, wander, wanderLength, seed);
        if (centerline.Count < 2 || radius <= 0) return [];
        var stoneRadius = Math.Max(1.0, radius);
        var period = stoneRadius * 2 * StoneGap;
        var line = Shape.Line(centerline, style == StrokeStyle.Stones ? stoneRadius : radius, EdgeOf(style), seed, ends);
        return line.Hits()
            .Where(cell => Paves(style, stoneRadius, period, coverage, cell.X, cell.Z, cell.Hit, seed))
            .Select(cell => new StrokeCell(cell.X, cell.Z));
    }

    /// <summary>The edge a stroke's line is drawn with.</summary>
    public static StrokeEdge EdgeOf(StrokeStyle style) => style switch
    {
        StrokeStyle.Rough   => StrokeEdge.Rough,
        StrokeStyle.Tapered => StrokeEdge.Tapered,
        _                   => StrokeEdge.Solid,
    };

    private static bool Paves(StrokeStyle style, double stoneRadius, double period,
        double coverage, int x, int z, PolylineHit hit, uint seed) => style switch
    {
        StrokeStyle.Worn   => PatternNoise.Unit(x, z, seed + 11) < coverage,
        StrokeStyle.Stones => StoneAt(stoneRadius, period, hit),
        _                => true,
    };

    private static bool StoneAt(double stoneRadius, double period, PolylineHit hit)
    {
        var offset = hit.Arc - Math.Round(hit.Arc / period) * period;
        return offset * offset + hit.Distance * hit.Distance <= stoneRadius * stoneRadius;
    }
}
