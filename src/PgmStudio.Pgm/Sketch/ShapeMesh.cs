using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Sketch;

/// <summary>
/// The surface a polygon stating <c>points</c> is laid as: the mesh. The points are unordered, each
/// <c>[x, z, height]</c> with the height a thickness over the shape's floor, and the build adds derived ones on
/// the rim of the ground the mesh does not move and on the board's edge. The surface is the Delaunay triangles
/// over all of them, eased toward a blur of itself by distance from the ground that stays.
/// </summary>
public static class ShapeMesh
{
    /// <summary>The side of the square of columns that yields one derived point, in blocks.</summary>
    public const int PointSpacing = 3;

    /// <summary>How near a stated point a derived one is left out, in blocks: only one standing on it, so the
    /// rim beside a stated point holds the surface to the ground there.</summary>
    public const double OverrideReach = 0;

    /// <summary>The most a column is eased toward the blurred surface, as a share.</summary>
    public const double EaseMost = 0.6;

    /// <summary>The blur's standard deviation, in blocks.</summary>
    public const double EaseSigma = 1.0;

    /// <summary>The distance from ground that stays within which a column is not eased, in blocks.</summary>
    public const double EaseFrom = 1;

    /// <summary>The distance over which the easing grows to <see cref="EaseMost"/>, in blocks.</summary>
    public const double EaseOver = 4;

    private const int BlurReach = 4;

    /// <summary>Whether the shape states points a mesh can be laid through.</summary>
    public static bool Is(SketchShape shape) => shape.Points is { Length: > 0 } && Unread(shape) is null;

    /// <summary>Why a stated <c>points</c> is not read, or null where it is or none is stated.</summary>
    public static string? Unread(SketchShape shape)
    {
        if (shape.Points is not { Length: > 0 } points) return null;
        if (shape.Type is not (ShapeKinds.Polygon or ShapeKinds.Lasso))
            return $"states `points` and is a {shape.Type ?? "shape"}";
        if (shape.Frames is { Length: > 0 } || shape.Sides is not null || shape.HeightMode is not null
            || shape.AnchorHeights is not null)
            return "states `points` beside `frames`, `sides`, `height_mode` or `anchor_heights`";
        for (var at = 0; at < points.Length; at++)
            if (points[at] is not { Length: 3 } point || point.Any(value => !double.IsFinite(value)))
                return $"states a point ({at + 1}) that is not `[x, z, height]`";
        return null;
    }

    /// <summary>The course each column of the mesh stands at: its highest block's y.
    /// <para><paramref name="own"/> are the mesh's columns with the course each stands at before it.
    /// <paramref name="staying"/> answers the top course of a column of ground the mesh does not move, and null
    /// elsewhere. <paramref name="beyond"/> are the columns the mesh's images cover. <paramref name="stated"/>
    /// are the stated points as <c>(x, z, course)</c>, and <paramref name="images"/> carry a point of the plan
    /// to each of its images.</para>
    /// <para>A derived point stands on every <see cref="PointSpacing"/> square of the staying ground's rim, at
    /// that ground's course, and of the mesh's own columns beside no ground, at the course they stand at. A
    /// derived point within <see cref="OverrideReach"/> of a stated one is left out, as is a stated point over
    /// staying ground. A stated point past the mesh's outline states its edge, and then no point is derived on
    /// the columns beside no ground. Every point is joined by its images, so the surface runs on across a line of
    /// symmetry.</para></summary>
    public static Dictionary<(int X, int Z), int> Courses(
        IReadOnlyDictionary<(int X, int Z), int> own, Func<(int X, int Z), int?> staying,
        IReadOnlySet<(int X, int Z)> beyond, IReadOnlyList<(double X, double Z, double Course)> stated,
        IReadOnlyList<Func<double, double, (double X, double Z)>> images)
    {
        var courses = new Dictionary<(int X, int Z), int>();
        if (own.Count == 0) return courses;
        var columns = own.Keys.OrderBy(cell => cell.X).ThenBy(cell => cell.Z).ToList();

        var kept = stated.Where(point => staying(((int)Math.Floor(point.X), (int)Math.Floor(point.Z))) is null).ToList();
        var edgeStated = kept.Any(point =>
        {
            var at = ((int)Math.Floor(point.X), (int)Math.Floor(point.Z));
            return !own.ContainsKey(at) && !beyond.Contains(at);
        });
        var derived = new Dictionary<(int, int, bool), (double X, double Z, double Course)>();
        foreach (var cell in columns)
            foreach (var (dx, dz) in Around)
            {
                var beside = (X: cell.X + dx, Z: cell.Z + dz);
                if (own.ContainsKey(beside) || beyond.Contains(beside)) continue;
                var rim = staying(beside);
                if (rim is null && edgeStated) continue;
                var (at, course) = rim is { } held ? (beside, held) : (cell, own[cell]);
                derived.TryAdd((Math.DivRem(at.X - Mod(at.X), PointSpacing).Quotient,
                                Math.DivRem(at.Z - Mod(at.Z), PointSpacing).Quotient, rim is null),
                               (at.X + 0.5, at.Z + 0.5, course));
            }

        var points = new List<(double X, double Z, double Course)>(kept);
        points.AddRange(derived.Values.Where(point => !kept.Any(near =>
            Math.Sqrt((near.X - point.X) * (near.X - point.X) + (near.Z - point.Z) * (near.Z - point.Z)) <= OverrideReach)));
        foreach (var point in points.ToList())
            foreach (var image in images)
            {
                var (x, z) = image(point.X, point.Z);
                points.Add((x, z, point.Course));
            }
        if (points.Count == 0) return courses;

        int minX = columns.Min(cell => cell.X) - BlurReach, maxX = columns.Max(cell => cell.X) + BlurReach;
        int minZ = columns.Min(cell => cell.Z) - BlurReach, maxZ = columns.Max(cell => cell.Z) + BlurReach;
        int width = maxX - minX + 1, depth = maxZ - minZ + 1;

        // A column is read at its centre, which the grid's own corner is moved to.
        var seen = new HashSet<(long, long)>();
        var plan = new List<double[]>();
        var heights = new List<double>();
        foreach (var point in points)
        {
            if (!seen.Add(((long)Math.Round(point.X * 1e6), (long)Math.Round(point.Z * 1e6)))) continue;
            plan.Add([point.X - 0.5 - minX, point.Z - 0.5 - minZ]);
            heights.Add(point.Course);
        }
        var surface = Triangulation.Raster(plan, heights, Delaunay.Triangulate(plan), width, depth);
        var stays = new bool[width * depth];
        for (var z = 0; z < depth; z++)
            for (var x = 0; x < width; x++)
                if (staying((x + minX, z + minZ)) is { } course)
                {
                    surface[z * width + x] = course;
                    stays[z * width + x] = true;
                }

        var blurred = Blurred(surface, width, depth);
        var reach = (int)Math.Ceiling(EaseFrom + EaseOver);
        foreach (var cell in columns)
        {
            int x = cell.X - minX, z = cell.Z - minZ;
            var nearest = double.PositiveInfinity;
            for (var dz = -reach; dz <= reach; dz++)
                for (var dx = -reach; dx <= reach; dx++)
                {
                    int nx = x + dx, nz = z + dz;
                    if (nx < 0 || nz < 0 || nx >= width || nz >= depth || !stays[nz * width + nx]) continue;
                    nearest = Math.Min(nearest, Math.Sqrt(dx * dx + dz * dz));
                }
            var weight = Math.Clamp((nearest - EaseFrom) / EaseOver, 0, 1) * EaseMost;
            var at = z * width + x;
            courses[cell] = (int)Math.Round(surface[at] * (1 - weight) + blurred[at] * weight, MidpointRounding.AwayFromZero);
        }
        return courses;
    }

    private static readonly IReadOnlyList<(int X, int Z)> Around = Column.Steps(Neighbours.Four);

    private static int Mod(int value) => ((value % PointSpacing) + PointSpacing) % PointSpacing;

    /// <summary>The field under a Gaussian of <see cref="EaseSigma"/>, a cell past the grid's edge read as the
    /// edge cell.</summary>
    private static double[] Blurred(double[] field, int width, int depth)
    {
        var kernel = new double[2 * BlurReach + 1];
        for (var at = -BlurReach; at <= BlurReach; at++) kernel[at + BlurReach] = Math.Exp(-at * at / (2 * EaseSigma * EaseSigma));
        var sum = kernel.Sum();
        var along = new double[field.Length];
        for (var z = 0; z < depth; z++)
            for (var x = 0; x < width; x++)
            {
                var total = 0.0;
                for (var at = -BlurReach; at <= BlurReach; at++)
                    total += kernel[at + BlurReach] * field[z * width + Math.Clamp(x + at, 0, width - 1)];
                along[z * width + x] = total / sum;
            }
        var across = new double[field.Length];
        for (var z = 0; z < depth; z++)
            for (var x = 0; x < width; x++)
            {
                var total = 0.0;
                for (var at = -BlurReach; at <= BlurReach; at++)
                    total += kernel[at + BlurReach] * along[Math.Clamp(z + at, 0, depth - 1) * width + x];
                across[z * width + x] = total / sum;
            }
        return across;
    }
}
