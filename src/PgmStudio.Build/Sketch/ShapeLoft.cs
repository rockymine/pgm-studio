using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Sketch;

/// <summary>
/// The surface a shape stating <c>frames</c> is laid as: the loft through its own points and every further
/// frame, read as a thickness over the shape's floor. A polygon's and a lasso's frames are closed rings, a
/// polyline's are open lines. A point <c>[x, z, height]</c> is the middle of the top course of a column
/// <c>height</c> thick, so the surface runs through every stated point.
/// </summary>
public static class ShapeLoft
{
    /// <summary>Samples of a section per block of its length.</summary>
    public const int SamplesPerBlock = 4;

    /// <summary>How far apart two points may lie and still be one, in blocks.</summary>
    private const double Same = 1e-6;

    /// <summary>Whether the shape states frames a loft can be laid through: a polygon, a lasso or a polyline
    /// with a height at each of its own points and at least one further frame of points.</summary>
    public static bool Is(SketchShape shape) => Unread(shape) is null && shape.Frames is { Length: > 0 };

    /// <summary>Why a stated <c>frames</c> is not read, or null where it is or none is stated.</summary>
    public static string? Unread(SketchShape shape)
    {
        if (shape.Frames is not { Length: > 0 } frames) return null;
        if (shape.Type is not (ShapeKinds.Polygon or ShapeKinds.Lasso or ShapeKinds.Polyline))
            return $"states `frames` and is a {shape.Type ?? "shape"}";
        var least = shape.Type == ShapeKinds.Polyline ? 2 : 3;
        if (shape.Vertices is not { } vertices || vertices.Length < least
            || shape.AnchorHeights is not { } heights || heights.Length != vertices.Length)
            return "states `frames` and no height at each of its own points, which are its first frame";
        for (var at = 0; at < frames.Length; at++)
            if (frames[at] is not { Length: > 0 } frame || frame.Any(point => point is not { Length: 3 }))
                return $"states a frame ({at + 1}) that is not a list of `[x, z, height]` points";
        return null;
    }

    /// <summary>The thickness the loft gives at a point of the plan, over the shape's floor. A column of the
    /// shape's footprint no sample fell in reads the nearest column one did.
    /// <para>A polyline whose own points are their own image under one of <paramref name="axes"/> lies on the
    /// board's centre line: its further frames' images are joined ahead of it, last frame first, so the loft
    /// is one surface across the line.</para></summary>
    public static Func<double, double, double> Thickness(SketchShape shape, IReadOnlyList<string> axes, double cx, double cz)
    {
        var floor = Math.Max(0, (int)Math.Round(shape.Floor ?? 0));
        var closed = shape.Type != ShapeKinds.Polyline;
        var frames = Chain(shape, axes, cx, cz)
            .Select(frame => (IReadOnlyList<Vec3>)[.. (closed ? frame.Append(frame[0]) : frame)
                .Select(point => new Vec3(point[0] - 0.5, floor + point[2] - 1, point[1] - 0.5))])
            .ToList();

        var lofted = new Dictionary<(int X, int Z), int>();
        foreach (var (x, y, z) in Loft.Blocks(frames, SamplesPerBlock))
            if (!lofted.TryGetValue((x, z), out var top) || y + 1 - floor > top) lofted[(x, z)] = y + 1 - floor;

        var columns = lofted.OrderBy(column => column.Key.X).ThenBy(column => column.Key.Z).ToList();
        return (x, z) =>
        {
            var cell = ((int)Math.Floor(x), (int)Math.Floor(z));
            if (lofted.TryGetValue(cell, out var thickness)) return thickness;
            var (nearest, least) = (1, long.MaxValue);
            foreach (var (at, value) in columns)
            {
                long dx = at.X - cell.Item1, dz = at.Z - cell.Item2;
                if (dx * dx + dz * dz < least) (nearest, least) = (value, dx * dx + dz * dz);
            }
            return lofted[cell] = nearest;
        };
    }

    /// <summary>The frames in the order they are lofted, each a list of <c>[x, z, height]</c>: the shape's own
    /// points first, or, for a polyline lying on the centre line, the images of its further frames ahead of
    /// them.</summary>
    public static List<double[][]> Chain(SketchShape shape, IReadOnlyList<string> axes, double cx, double cz)
    {
        var own = shape.Vertices!.Select((vertex, at) => new[] { vertex[0], vertex[1], shape.AnchorHeights![at] }).ToArray();
        var chain = new List<double[][]> { own };
        chain.AddRange(shape.Frames!);
        if (shape.Type != ShapeKinds.Polyline) return chain;

        foreach (var axis in axes)
        {
            double[] Image(double[] point)
            {
                var (x, z) = Symmetry.Apply(point[0], point[1], axis, cx, cz);
                return [x, z, point[2]];
            }
            bool Lands(int at, int on) => Image(own[at]) is var image
                && Math.Abs(image[0] - own[on][0]) < Same && Math.Abs(image[1] - own[on][1]) < Same
                && Math.Abs(image[2] - own[on][2]) < Same;

            var inPlace = Enumerable.Range(0, own.Length).All(at => Lands(at, at));
            var turned = !inPlace && Enumerable.Range(0, own.Length).All(at => Lands(at, own.Length - 1 - at));
            if (!inPlace && !turned) continue;

            var images = shape.Frames!.Reverse()
                .Select(frame => (turned ? frame.Reverse() : frame).Select(Image).ToArray());
            return [.. images, .. chain];
        }
        return chain;
    }
}
