using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Sketch;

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

    private const int SurfaceMargin = 4;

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

    /// <summary>The course of each column of the mesh: its highest block's y, from the stated and the derived points.</summary>
    public static Dictionary<Column, int> Courses(
        IReadOnlyDictionary<Column, int> own, Func<Column, int?> staying,
        IReadOnlySet<Column> beyond, IReadOnlyList<(double X, double Z, double Course)> stated,
        IReadOnlyList<Func<double, double, (double X, double Z)>> images)
    {
        var courses = new Dictionary<Column, int>();
        if (own.Count == 0) return courses;
        var columns = own.Keys.OrderBy(cell => cell.X).ThenBy(cell => cell.Z).ToList();

        var kept = stated.Where(point => staying(Column.Holding(point.X, point.Z)) is null).ToList();
        var edgeStated = kept.Any(point =>
        {
            var at = Column.Holding(point.X, point.Z);
            return !own.ContainsKey(at) && !beyond.Contains(at);
        });
        var derived = new Dictionary<(Column Square, bool OnEdge), (double X, double Z, double Course)>();
        foreach (var cell in columns)
            foreach (var beside in cell.Beside())
            {
                if (own.ContainsKey(beside) || beyond.Contains(beside)) continue;
                var rim = staying(beside);
                if (rim is null && edgeStated) continue;
                var (at, course) = rim is { } held ? (beside, held) : (cell, own[cell]);
                var middle = at.Centre;
                derived.TryAdd((Column.CellHolding(at.X, at.Z, PointSpacing), rim is null), (middle[0], middle[1], course));
            }

        var points = new List<(double X, double Z, double Course)>(kept);
        points.AddRange(derived.Values.Where(point => !kept.Any(near =>
            Polyline.Length([[near.X, near.Z], [point.X, point.Z]]) <= OverrideReach)));
        foreach (var point in points.ToList())
            foreach (var image in images)
            {
                var (x, z) = image(point.X, point.Z);
                points.Add((x, z, point.Course));
            }
        if (points.Count == 0) return courses;

        var grid = ColumnRect.Around(columns).Grown(SurfaceMargin);
        var frame = new Frame(grid.At(0));
        var mesh = Shape.Mesh([.. points.Select(point =>
        {
            var (x, z) = frame.ToLocal(point.X, point.Z);
            return new[] { x, z, point.Course };
        })]);
        var surface = mesh.Heights(frame.ToLocal(grid));
        foreach (var cell in grid.Cells())
            if (staying(cell) is { } course) surface[grid.IndexOf(cell)] = course;

        var blurred = Gaussian.Blur(surface, grid.Width, grid.Depth, EaseSigma);
        var toStaying = DistanceTransform.ToNearest(grid, cell => staying(cell) is not null);
        foreach (var cell in columns)
        {
            var at = grid.IndexOf(cell);
            var weight = Math.Clamp((toStaying[at] - EaseFrom) / EaseOver, 0, 1) * EaseMost;
            courses[cell] = (int)Math.Round(surface[at] * (1 - weight) + blurred[at] * weight, MidpointRounding.AwayFromZero);
        }
        return courses;
    }
}
