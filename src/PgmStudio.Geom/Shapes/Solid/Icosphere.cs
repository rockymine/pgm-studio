namespace PgmStudio.Geom;

/// <summary>A ball of triangles about the origin, grown from an icosahedron.</summary>
public sealed record Icosphere(IReadOnlyList<Vec3> Points, IReadOnlyList<(int A, int B, int C)> Faces)
{
    private static readonly (int A, int B, int C)[] Icosahedron =
    [
        (0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6),
        (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10),
        (8, 6, 7), (9, 8, 1),
    ];

    /// <summary>The ball with every triangle split in four <paramref name="splits"/> times.</summary>
    /// <param name="splits">How many times every triangle is split.</param>
    /// <param name="placed">Where a new point of a split goes, split 0 the corners.</param>
    public static Icosphere Of(int splits, Func<Vec3, int, Vec3> placed)
    {
        var minor = 2.0 / (1 + Math.Sqrt(5));
        Vec3[] corners =
        [
            new(-minor, 1, 0), new(minor, 1, 0), new(-minor, -1, 0), new(minor, -1, 0),
            new(0, -minor, 1), new(0, minor, 1), new(0, -minor, -1), new(0, minor, -1),
            new(1, 0, -minor), new(1, 0, minor), new(-1, 0, -minor), new(-1, 0, minor),
        ];
        var points = corners.Select(corner => placed(corner, 0)).ToList();
        IReadOnlyList<(int A, int B, int C)> faces = Icosahedron;
        for (var split = 1; split <= splits; split++) faces = Split(points, faces, middle => placed(middle, split));
        return new Icosphere(points, faces);
    }

    private static List<(int A, int B, int C)> Split(List<Vec3> points, IReadOnlyList<(int A, int B, int C)> faces, Func<Vec3, Vec3> placed)
    {
        var midpoints = new Dictionary<(int, int), int>();
        int Middle(int from, int to)
        {
            var key = (Math.Min(from, to), Math.Max(from, to));
            if (midpoints.TryGetValue(key, out var known)) return known;
            var (start, end) = (points[from], points[to]);
            var middle = (start + end) * 0.5;
            var reach = (start.Length + end.Length) / 2 / Math.Max(1e-12, middle.Length);
            points.Add(placed(middle * reach));
            return midpoints[key] = points.Count - 1;
        }
        var split = new List<(int A, int B, int C)>(faces.Count * 4);
        foreach (var (a, b, c) in faces)
        {
            var (ab, bc, ca) = (Middle(a, b), Middle(b, c), Middle(c, a));
            split.AddRange([(a, ab, ca), (b, bc, ab), (c, ca, bc), (ab, bc, ca)]);
        }
        return split;
    }

    /// <summary>The ball with every point moved.</summary>
    public Icosphere Moved(Func<Vec3, Vec3> move) => this with { Points = [.. Points.Select(move)] };

    /// <summary>The blocks from every triangle in to <paramref name="centre"/>, a block standing about each whole coordinate.</summary>
    public HashSet<BlockPlace> Blocks(Vec3 centre)
    {
        var blocks = new HashSet<BlockPlace>();
        var last = new BlockPlace(int.MinValue, int.MinValue, int.MinValue);
        foreach (var (a, b, c) in Faces)
        {
            var (cornerA, cornerB, cornerC) = (Points[a], Points[b], Points[c]);
            var steps = (int)((cornerA - cornerB).Length * 2) + 1;
            for (var step = 0; step < steps; step++)
            {
                var from = cornerB + (cornerA - cornerB) * ((double)step / steps);
                var across = cornerC - from;
                var surfaces = Samples(across);
                for (var index = 0; index <= surfaces; index++)
                {
                    var surface = from + across * ((double)index / surfaces);
                    var inward = centre - surface;
                    var depths = Samples(inward);
                    for (var depth = 0; depth <= depths; depth++)
                    {
                        var point = surface + inward * ((double)depth / depths);
                        var block = Column.BlockHolding(point.X + 0.5, point.Y + 0.5, point.Z + 0.5);
                        if (block != last) blocks.Add(last = block);
                    }
                }
            }
        }
        return blocks;
    }

    private static int Samples(Vec3 span) => Math.Max(1, (int)(span.Length * 5));

    /// <summary>The course the middle block of a ball stands at with its foot on <paramref name="floor"/>.</summary>
    public static int MiddleCourse(double radius, double floor) => (int)Math.Round(floor + radius - 0.5);
}
