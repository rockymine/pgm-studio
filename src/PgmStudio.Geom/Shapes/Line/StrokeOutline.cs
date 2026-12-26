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
        var count = centreline.Count;
        var ring = Ribbon.Uniform(centreline, radius * 2);
        if (ring.Count != 2 * count) return ring;
        if (widths is { IsByPlace: true })
        {
            var (middle, left, right) = (EveryBlock(centreline, centreline), EveryBlock(ring[..count], centreline), EveryBlock([.. ring[count..].Reverse<double[]>()], centreline));
            count = middle.Count;
            ring = [.. middle.Select((point, at) => Moved(point, left[at], at)), .. middle.Select((point, at) => Moved(point, right[at], at)).Reverse()];
            centreline = middle;
        }
        else if (widths is not null)
            ring = Ribbon.Varied(centreline,
                [.. Enumerable.Range(0, count).Select(at => radius * widths.ShareAt(at, count, 1, 0, 0))],
                [.. Enumerable.Range(0, count).Select(at => radius * widths.ShareAt(at, count, -1, 0, 0))]);
        if (ends != LineEnds.Round || Polyline.IsClosed(centreline)) return ring;
        var (last, first) = (Cap(centreline[^1], ring[count - 1], ring[count]), Cap(centreline[0], ring[^1], ring[0]));
        if (widths is { IsByPlace: true })
            (last, first) = (last.Select(point => Moved(centreline[^1], point, count - 1)), first.Select(point => Moved(centreline[0], point, 0)));
        var closing = first.ToList();
        ring.InsertRange(count, last);
        ring.AddRange(closing);
        return ring;

        double[] Moved(double[] middle, double[] edge, int at)
        {
            double alongX = edge[0] - middle[0], alongZ = edge[1] - middle[1], length = double.Hypot(alongX, alongZ);
            if (length <= 0) return edge;
            double[] At(double reach) => [middle[0] + alongX / length * reach, middle[1] + alongZ / length * reach];
            var found = 0.0;
            for (var next = ReachStep; next <= radius * widths.ShareAt(at, count, 1, At(next)[0], At(next)[1]); next += ReachStep) found = next;
            return At(found);
        }
    }

    private static List<double[]> EveryBlock(IReadOnlyList<double[]> points, IReadOnlyList<double[]> centreline)
    {
        List<double[]> dense = [points[0]];
        for (var leg = 1; leg < points.Count; leg++)
        {
            double[] from = points[leg - 1], to = points[leg];
            var steps = Math.Max(1, (int)Math.Ceiling(double.Hypot(centreline[leg][0] - centreline[leg - 1][0], centreline[leg][1] - centreline[leg - 1][1])));
            for (var step = 1; step <= steps; step++)
                dense.Add([from[0] + (to[0] - from[0]) * step / steps, from[1] + (to[1] - from[1]) * step / steps]);
        }
        return dense;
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
