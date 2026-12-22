namespace PgmStudio.Geom.Algorithms;

/// <summary>How a line stops at its first and last point: cut square there, or rounded by a half circle of its half-width.</summary>
public enum LineEnds { Square, Round }

/// <summary>The closed outline of a line's band, its ends square or round.</summary>
public static class StrokeOutline
{
    private const int CapSteps = 8;

    /// <summary>The closed outline <paramref name="radius"/> blocks to each side of the line; empty for a bare line.</summary>
    public static List<double[]> Ring(IReadOnlyList<double[]> centerline, double radius, LineWidths? widths = null,
                                      LineEnds ends = LineEnds.Square)
    {
        if (centerline.Count < 2 || radius <= 0) return [];
        var count = centerline.Count;
        var ring = widths is null
            ? Ribbon.Uniform(centerline, radius * 2)
            : Ribbon.Varied(centerline,
                [.. Enumerable.Range(0, count).Select(at => radius * widths.ShareAt(at, count, 1))],
                [.. Enumerable.Range(0, count).Select(at => radius * widths.ShareAt(at, count, -1))]);
        if (ends == LineEnds.Square || ring.Count != 2 * count || Polyline.IsClosed(centerline)) return ring;
        ring.InsertRange(count, Cap(centerline[^1], ring[count - 1], ring[count]));
        ring.AddRange(Cap(centerline[0], ring[^1], ring[0]));
        return ring;
    }

    private static IEnumerable<double[]> Cap(double[] centre, double[] from, double[] to)
    {
        double fromX = from[0] - centre[0], fromZ = from[1] - centre[1], toX = to[0] - centre[0], toZ = to[1] - centre[1];
        var start = Math.Atan2(fromZ, fromX);
        var (fromRadius, toRadius) = (double.Hypot(fromX, fromZ), double.Hypot(toX, toZ));
        for (var step = 1; step < CapSteps; step++)
        {
            var share = step / (double)CapSteps;
            var angle = start - Math.PI * share;
            var reach = fromRadius + (toRadius - fromRadius) * share;
            yield return [centre[0] + reach * Math.Cos(angle), centre[1] + reach * Math.Sin(angle)];
        }
    }
}
