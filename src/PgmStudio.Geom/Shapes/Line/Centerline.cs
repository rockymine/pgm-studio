namespace PgmStudio.Geom.Algorithms;

/// <summary>The dense curve a drawn open chain of points is read as.</summary>
public static class Centerline
{
    /// <summary>Curve samples per drawn segment. A parity constant: the JS twin in
    /// <c>geometry/stroke.js</c> must smooth by the same count or the drawn band and the exported one
    /// differ.</summary>
    public const int SmoothSamples = 8;

    /// <summary>The dense curve through the drawn points, each keeping the height it states.</summary>
    public static List<double[]> Of(IReadOnlyList<double[]> vertices)
    {
        if (vertices.Count < 2) return [];
        var curve = vertices.Count == 2 ? Subdivide(vertices[0], vertices[1]) : CatmullRom.Spline(vertices, SmoothSamples);
        for (var drawn = 0; drawn < vertices.Count; drawn++)
            if (vertices[drawn] is [_, _, var height, ..])
                curve[drawn * SmoothSamples] = [.. curve[drawn * SmoothSamples][..2], height];
        return curve;
    }

    /// <summary>The line as <paramref name="steps"/> parts of equal length, its two ends kept.</summary>
    public static List<double[]> Even(IReadOnlyList<double[]> line, int steps)
    {
        var total = Polyline.Length(line);
        var even = new List<double[]>(steps + 1) { new[] { line[0][0], line[0][1] } };
        var segment = 0;
        var start = 0.0;
        var span = Span(line, 0);
        for (var k = 1; k < steps; k++)
        {
            var target = total * k / steps;
            while (start + span < target && segment < line.Count - 2)
            {
                start += span;
                segment++;
                span = Span(line, segment);
            }
            var t = span > 0 ? (target - start) / span : 0;
            double[] a = line[segment], b = line[segment + 1];
            even.Add([a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t]);
        }
        even.Add([line[^1][0], line[^1][1]]);
        return even;
    }

    /// <summary>Every point moved to its left by its own distance, square to the points beside it.</summary>
    public static List<double[]> Aside(IReadOnlyList<double[]> line, IReadOnlyList<double> distances) =>
        [.. line.Select((point, at) =>
        {
            var (normalX, normalZ) = NormalAt(line, at);
            return new[] { point[0] + normalX * distances[at], point[1] + normalZ * distances[at] };
        })];

    private static double Span(IReadOnlyList<double[]> line, int segment)
    {
        double dx = line[segment + 1][0] - line[segment][0], dz = line[segment + 1][1] - line[segment][1];
        return Math.Sqrt(dx * dx + dz * dz);
    }

    private static (double X, double Z) NormalAt(IReadOnlyList<double[]> line, int i)
    {
        double[] before = line[Math.Max(0, i - 1)], after = line[Math.Min(line.Count - 1, i + 1)];
        double tx = after[0] - before[0], tz = after[1] - before[1];
        var length = Math.Sqrt(tx * tx + tz * tz);
        return length < 1e-9 ? (0, 0) : (-tz / length, tx / length);
    }

    // The same point count a spline of one segment gives, so a straight stroke and a curved one vary at the
    // same rate along their length.
    private static List<double[]> Subdivide(double[] from, double[] to)
    {
        var points = new List<double[]>(SmoothSamples + 1);
        for (var i = 0; i <= SmoothSamples; i++)
        {
            var t = i / (double)SmoothSamples;
            points.Add([from[0] + (to[0] - from[0]) * t, from[1] + (to[1] - from[1]) * t]);
        }
        return points;
    }
}
