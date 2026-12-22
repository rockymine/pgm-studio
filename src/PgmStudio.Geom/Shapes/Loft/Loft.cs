namespace PgmStudio.Geom.Algorithms;

/// <summary>The surface Arceon draws through lines of points: splines along the lines, and splines across them.</summary>
public static class Loft
{
    /// <summary>The block under every sample of the surface, in the order drawn, so a block can repeat.</summary>
    public static List<(int X, int Y, int Z)> Blocks(IReadOnlyList<Shape> lines, int perBlock = 3)
    {
        if (lines.Count == 0) throw new ArgumentException("A loft needs a line.", nameof(lines));
        var points = Math.Max(2, lines.Max(line => line.Points.Count));
        var resampled = lines
            .Select(line => Resampled([.. line.Points.Select(point => new Vec3(point[0], point[2] + 0.5, point[1]))], points))
            .ToList();
        if (resampled.Count == 1) resampled.Add(resampled[0]);

        var rails = Enumerable.Range(0, points)
            .Select(j => new BezierSpline([.. resampled.Select(line => line[j])]))
            .ToArray();
        var cuts = Math.Max(1, (int)(5 * rails.Max(rail => rail.Length)));
        var spans = resampled.Count - 1;

        var blocks = new List<(int X, int Y, int Z)>();
        var across = new Vec3[points];
        for (var cut = 0; cut <= cuts; cut++)
        {
            var at = (double)cut / cuts * spans;
            for (var j = 0; j < points; j++) across[j] = rails[j].Point(at);
            var section = new BezierSpline(across);
            foreach (var sample in section.Sample(Math.Max(2, (int)(section.Length * perBlock))))
                blocks.Add(Column.BlockHolding(sample.X, sample.Y, sample.Z));
        }
        return blocks;
    }

    private static Vec3[] Resampled(Vec3[] line, int points)
    {
        if (line.Length == points) return line;
        if (line.Length == 1) return Enumerable.Repeat(line[0], points).ToArray();
        return new BezierSpline(line).Sample(points);
    }
}
