using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Build.Brushes;

/// <summary>How the two long edges of a stroke run: at one width, wandering, or narrow at the ends.</summary>
public enum StrokeEdge { Solid, Rough, Tapered }

/// <summary>A line drawn with one of the stroke edges.</summary>
public static class StrokeLine
{
    private const int RoughPeriod = 8;
    private const double RoughSwing = 0.45;
    private const int RightRow = 512;

    /// <summary>The line <paramref name="halfWidth"/> to each side of a centreline, a rough edge drawn from <paramref name="seed"/>.</summary>
    public static Shape Of(IReadOnlyList<double[]> centreline, double halfWidth, StrokeEdge edge, uint seed, LineEnds ends = LineEnds.Square) =>
        Shape.Line(centreline, halfWidth, ends, edge switch
        {
            StrokeEdge.Rough => LineWidths.Of([.. Enumerable.Range(0, centreline.Count).Select(at => (Share(at, 0, seed), Share(at, RightRow, seed)))]),
            StrokeEdge.Tapered => LineWidths.Tapered,
            _ => null,
        });

    private static double Share(int at, int row, uint seed) =>
        1 - RoughSwing + 2 * RoughSwing * PatternNoise.Value(at, row, seed, RoughPeriod);
}
