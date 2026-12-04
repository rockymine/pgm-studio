namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// The boulder brush of the Arceon WorldEdit plugin, as pure geometry: a lumpy icosphere, scaled to a size, laid
/// at the ground's angle, and filled from its surface to its centre. Deterministic from a seed.
///
/// <para>The body is twelve icosahedron points, each non-zero coordinate scaled by its own random factor in
/// 0.75 to 1.25 and the whole turned by one random angle about the vertical, then every triangle split in four
/// <see cref="Smoothness"/> times with each new midpoint pushed out to its two ends' mean distance and a little
/// past it. Each triangle is swept from one edge to its third corner at two steps a block and five points a
/// block, and every surface point is joined to the centre by a line of five points a block; every point rounds
/// to the block it falls in.</para>
/// </summary>
public static class ArceonBoulder
{
    /// <summary>How many times each triangle of the icosahedron is split. Two is a rounded body that keeps a
    /// few lumps.</summary>
    public const int Smoothness = 2;

    /// <summary>The steepest ground a body is laid on, in degrees. Steeper ground is a face.</summary>
    public const int SteepestLie = 45;

    /// <summary>A gradient under this, in blocks of rise per block of run, is laid as level ground.</summary>
    private const double Level = 0.05;

    private static readonly (int A, int B, int C)[] Faces =
    [
        (0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6),
        (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10),
        (8, 6, 7), (9, 8, 1),
    ];

    /// <summary>The blocks of one boulder <paramref name="size"/> blocks across, centred on the origin block and
    /// laid on ground rising <paramref name="rise"/> blocks per block along x and z: tilted so its up axis
    /// stands square to that ground, at most <see cref="SteepestLie"/> degrees. Only the largest piece joined
    /// face to face is answered (<see cref="BlockPieces.Largest"/>).</summary>
    public static HashSet<(int X, int Y, int Z)> Body(double size, uint seed, (double X, double Z) rise)
    {
        var rng = new Rng(seed);
        var (points, faces) = IcoSphere(Smoothness, rng);
        var half = Math.Max(0.5, size / 2);
        var tilt = Tilt(rise);
        var vertices = points.Select(point => tilt(point * half)).ToArray();

        var cells = new HashSet<(int X, int Y, int Z)>();
        foreach (var (a, b, c) in faces)
        {
            var (cornerA, cornerB, cornerC) = (vertices[a], vertices[b], vertices[c]);
            var steps = (int)((cornerA - cornerB).Length * 2) + 1;
            for (var step = 0; step < steps; step++)
            {
                var from = cornerB + (cornerA - cornerB) * ((double)step / steps);
                foreach (var surface in Line(from, cornerC))
                foreach (var point in Line(surface, default))
                    cells.Add(Round(point));
            }
        }
        return BlockPieces.Largest(cells);
    }

    /// <summary>A boulder of <see cref="Body"/> laid on ground rising <paramref name="rise"/> blocks per block,
    /// its centre on the ground course at the origin column. Each block's <c>Y</c> counts from the first course
    /// over the ground there, and the ground is the plane through that course at the given rise. Every column of
    /// the body reaches down to the <see cref="Bed"/> course under the plane and no deeper, so a rim standing
    /// over the slope is carried down to it; a block under the plane is <c>Buried</c>.</summary>
    public static List<(int X, int Y, int Z, bool Buried)> Laid(double size, uint seed, (double X, double Z) rise)
    {
        var laid = new List<(int X, int Y, int Z, bool Buried)>();
        foreach (var column in Body(size, seed, rise).GroupBy(block => (block.X, block.Z)))
        {
            var (x, z) = column.Key;
            var ground = (int)Math.Round(rise.X * x + rise.Z * z);
            var top = column.Max(block => block.Y) - 1;
            if (top < ground) continue;
            var heights = column.Select(block => block.Y - 1).Where(y => y >= ground).ToHashSet();
            var underside = heights.Min();
            for (var y = ground - Bed; y < underside; y++) heights.Add(y);
            laid.AddRange(heights.Select(y => (x, y, z, y < ground)));
        }
        var kept = BlockPieces.Largest(laid.Select(block => (block.X, block.Y, block.Z)));
        return [.. laid.Where(block => kept.Contains((block.X, block.Y, block.Z)))
            .OrderBy(block => block.Y).ThenBy(block => block.Z).ThenBy(block => block.X)];
    }

    /// <summary>How many courses of a laid boulder stand under the ground plane.</summary>
    public const int Bed = 1;

    /// <summary>The turn that lays a body on ground of the given gradient: the body's +x side is swung to face
    /// uphill and tipped up by the ground's angle, held to <see cref="SteepestLie"/>.</summary>
    private static Func<Vec3, Vec3> Tilt((double X, double Z) rise)
    {
        var gradient = Math.Sqrt(rise.X * rise.X + rise.Z * rise.Z);
        if (gradient < Level) return point => point;
        var pitch = Math.Min(Math.Atan(gradient), SteepestLie * Math.PI / 180);
        var (cosPitch, sinPitch) = (Math.Cos(pitch), Math.Sin(pitch));
        var (uphillX, uphillZ) = (rise.X / gradient, rise.Z / gradient);
        return point =>
        {
            var (along, up) = (point.X * cosPitch - point.Y * sinPitch, point.Y * cosPitch + point.X * sinPitch);
            return new Vec3(along * uphillX - point.Z * uphillZ, up, point.Z * uphillX + along * uphillZ);
        };
    }

    /// <summary>Arceon's icosphere of the given iterations, at a radius of about one: its points and its
    /// triangles.</summary>
    public static (Vec3[] Points, (int A, int B, int C)[] Faces) IcoSphere(int iterations, Rng rng)
    {
        var minor = 2.0 / (1 + Math.Sqrt(5));
        (double X, double Y, double Z)[] corners =
        [
            (-minor, 1, 0), (minor, 1, 0), (-minor, -1, 0), (minor, -1, 0), (0, -minor, 1), (0, minor, 1),
            (0, -minor, -1), (0, minor, -1), (1, 0, -minor), (1, 0, minor), (-1, 0, -minor), (-1, 0, minor),
        ];
        var turn = rng.NextDouble() * 2 * Math.PI;
        var (cosTurn, sinTurn) = (Math.Cos(turn), Math.Sin(turn));
        double Lump(double coordinate) => coordinate == 0 ? 0 : coordinate * (0.75 + rng.NextDouble() / 2);
        var points = new List<Vec3>();
        foreach (var (cornerX, cornerY, cornerZ) in corners)
        {
            var (x, y, z) = (Lump(cornerX), Lump(cornerY), Lump(cornerZ));
            points.Add(new Vec3(x * cosTurn - z * sinTurn, y, z * cosTurn + x * sinTurn));
        }

        var faces = Faces.ToList();
        var push = 2.0 + iterations * iterations;
        for (var iteration = 0; iteration < iterations; iteration++)
        {
            var midpoints = new Dictionary<(int, int), int>();
            int Mid(int from, int to)
            {
                var key = (Math.Min(from, to), Math.Max(from, to));
                if (midpoints.TryGetValue(key, out var known)) return known;
                var (start, end) = (points[from], points[to]);
                var middle = (start + end) * 0.5;
                var reach = (start.Length + end.Length) / 2 / Math.Max(1e-12, middle.Length);
                middle *= reach;
                middle = new Vec3(middle.X * (1 + rng.NextDouble() / push), middle.Y * (1 + rng.NextDouble() / push),
                                  middle.Z * (1 + rng.NextDouble() / push));
                points.Add(middle);
                return midpoints[key] = points.Count - 1;
            }
            var split = new List<(int A, int B, int C)>(faces.Count * 4);
            foreach (var (a, b, c) in faces)
            {
                var (ab, bc, ca) = (Mid(a, b), Mid(b, c), Mid(c, a));
                split.Add((a, ab, ca));
                split.Add((b, bc, ab));
                split.Add((c, ca, bc));
                split.Add((ab, bc, ca));
            }
            faces = split;
        }
        return ([.. points], [.. faces]);
    }

    /// <summary>The points from one end to the other, five a block, both ends included.</summary>
    private static IEnumerable<Vec3> Line(Vec3 from, Vec3 to)
    {
        var count = Math.Max(1, (int)((to - from).Length * 5));
        for (var index = 0; index <= count; index++) yield return from + (to - from) * ((double)index / count);
    }

    private static (int X, int Y, int Z) Round(Vec3 point) =>
        ((int)Math.Floor(point.X + 0.5), (int)Math.Floor(point.Y + 0.5), (int)Math.Floor(point.Z + 0.5));
}
