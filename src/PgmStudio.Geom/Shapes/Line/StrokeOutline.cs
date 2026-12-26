namespace PgmStudio.Geom;

/// <summary>How a line stops at its first and last point: cut square, rounded by a half circle, or cut square and narrow.</summary>
public enum LineEnds { Square, Round, Tapered }

/// <summary>The closed outline of a line's band, its ends square or round.</summary>
public static class StrokeOutline
{
    private const int CapSteps = 8;
    private const double ReachStep = 0.125;

    /// <summary>The closed outline <paramref name="radius"/> blocks to each side of the line; empty for a bare line.</summary>
    public static List<double[]> Ring(IReadOnlyList<double[]> centreline, double radius, LineWidths? widths = null,
                                      LineEnds ends = LineEnds.Square)
    {
        if (centreline.Count < 2 || radius <= 0) return [];
        if (widths is { IsByPlace: true }) centreline = EveryBlock(centreline);
        var count = centreline.Count;
        var ring = Ribbon.Uniform(centreline, radius * 2);
        if (widths is not null && ring.Count == 2 * count)
            ring = Ribbon.Varied(centreline,
                [.. Enumerable.Range(0, count).Select(at => Reach(centreline[at], ring[at], at, 1))],
                [.. Enumerable.Range(0, count).Select(at => Reach(centreline[at], ring[^(at + 1)], at, -1))]);
        if (ends != LineEnds.Round || ring.Count != 2 * count || Polyline.IsClosed(centreline)) return ring;
        var (last, first) = (Cap(centreline[^1], ring[count - 1], ring[count]), Cap(centreline[0], ring[^1], ring[0]));
        if (widths is { IsByPlace: true })
            (last, first) = (last.Select(point => Moved(centreline[^1], point, count - 1)), first.Select(point => Moved(centreline[0], point, 0)));
        var closing = first.ToList();
        ring.InsertRange(count, last);
        ring.AddRange(closing);
        return ring;

        double Reach(double[] middle, double[] edge, int at, int side)
        {
            if (!widths.IsByPlace) return radius * widths.ShareAt(at, count, side, edge[0], edge[1]);
            var (x, z) = Way(middle, edge);
            var reach = 0.0;
            for (var next = ReachStep; next <= radius * widths.ShareAt(at, count, side, middle[0] + x * next, middle[1] + z * next); next += ReachStep) reach = next;
            return reach;
        }

        double[] Moved(double[] middle, double[] edge, int at)
        {
            var ((x, z), reach) = (Way(middle, edge), Reach(middle, edge, at, 1));
            return [middle[0] + x * reach, middle[1] + z * reach];
        }
    }

    private static (double X, double Z) Way(double[] from, double[] to)
    {
        double alongX = to[0] - from[0], alongZ = to[1] - from[1];
        var length = double.Hypot(alongX, alongZ);
        return length > 0 ? (alongX / length, alongZ / length) : (0, 0);
    }

    private static List<double[]> EveryBlock(IReadOnlyList<double[]> centreline)
    {
        List<double[]> points = [centreline[0]];
        foreach (var (from, to) in centreline.Zip(centreline.Skip(1)))
        {
            var steps = Math.Max(1, (int)Math.Ceiling(double.Hypot(to[0] - from[0], to[1] - from[1])));
            for (var step = 1; step <= steps; step++)
                points.Add([from[0] + (to[0] - from[0]) * step / steps, from[1] + (to[1] - from[1]) * step / steps]);
        }
        return points;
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
