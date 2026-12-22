using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Build.Brushes;

/// <summary>How a stroke fills the band along its line.</summary>
public enum StrokeStyle
{
    /// <summary>The whole band at one width.</summary>
    Solid,
    /// <summary>The band with a share of its cells left bare.</summary>
    Worn,
    /// <summary>The band at a width that wanders.</summary>
    Rough,
    /// <summary>Discs along the line with gaps between them.</summary>
    Stones,
    /// <summary>The band wide in the middle and narrow at the ends.</summary>
    Tapered,
}

/// <summary>One cell a stroke claims.</summary>
public readonly record struct StrokeCell(int X, int Z);

/// <summary>The stroke brush: the cells a drawn line paves.</summary>
public static class StrokeFill
{
    private const double StoneGap = 1.9;

    /// <summary>The cells the stroke through <paramref name="points"/> paves; a worn one keeps <paramref name="coverage"/> of its band.</summary>
    public static IEnumerable<StrokeCell> Cells(
        IReadOnlyList<double[]> points, double radius, StrokeStyle style, double coverage, uint seed,
        double wander = 0, int? wanderLength = null, LineEnds ends = LineEnds.Square)
    {
        var centreline = WanderingLine.Of(points, wander, wanderLength, seed);
        if (centreline.Count < 2 || radius <= 0) return [];
        var stoneRadius = Math.Max(1.0, radius);
        var period = stoneRadius * 2 * StoneGap;
        var line = StrokeLine.Of(centreline, style == StrokeStyle.Stones ? stoneRadius : radius, EdgeOf(style), seed, ends);
        return line.Hits()
            .Where(cell => style switch
            {
                StrokeStyle.Worn => PatternNoise.Unit(cell.X, cell.Z, seed + 11) < coverage,
                StrokeStyle.Stones => Disc.Holds(stoneRadius, cell.Hit.Distance, cell.Hit.Arc - Math.Round(cell.Hit.Arc / period) * period),
                _ => true,
            })
            .Select(cell => new StrokeCell(cell.X, cell.Z));
    }

    /// <summary>The edge a stroke's line is drawn with.</summary>
    public static StrokeEdge EdgeOf(StrokeStyle style) => style switch
    {
        StrokeStyle.Rough   => StrokeEdge.Rough,
        StrokeStyle.Tapered => StrokeEdge.Tapered,
        _                   => StrokeEdge.Solid,
    };
}
