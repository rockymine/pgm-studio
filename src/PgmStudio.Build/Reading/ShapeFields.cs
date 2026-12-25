using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>A shape of a layout and the path to it.</summary>
/// <param name="Shape">The shape as drawn.</param>
/// <param name="Where">The path of the shape in the layout.</param>
public sealed record DrawnShape(SketchShape Shape, string Where)
{
    /// <summary>The shape as a message names it: by its id, or as a shape where it has none.</summary>
    public string Named => Shape.Id.Length > 0 ? $"shape '{Shape.Id}'" : "a shape";

    /// <summary>The id a finding is about, or null.</summary>
    public IReadOnlyList<string>? Subjects => Shape.Id.Length > 0 ? [Shape.Id] : null;

    /// <summary>One field of the shape; <paramref name="field"/> empty names the shape whole.</summary>
    public FieldPlace<TValue> At<TValue>(string field, TValue value) =>
        new(field.Length == 0 ? Where : $"{Where}.{field}", value, Named, Subjects);
}

/// <summary>The checked fields of one shape of a layout.</summary>
public static class ShapeFields
{
    private const string Shape = "layers[].layout.shapes[]";

    private static readonly string[] Centred = [ShapeKinds.Ellipse, ShapeKinds.Cylinder, ShapeKinds.Sphere];
    private static readonly string[] Wide = [.. Centred, ShapeKinds.Polyline];
    private static readonly string[] Pointed = [ShapeKinds.Polygon, ShapeKinds.Polyline];
    private static readonly string[] Boxes = [ShapeKinds.Rectangle, ShapeKinds.Box];
    private static readonly string[] Standing = [ShapeKinds.Box, ShapeKinds.Cylinder];

    /// <summary>The rows a shape has to pass before anything may walk its points and handles.</summary>
    internal static IReadOnlyList<FieldRow<DrawnShape>> Paired { get; } =
    [
        Of<double?>("vertices", "numbers in a point", SketchRules.DrawsNothing, new NumberIn("numbers", Least: 2),
            shape => Pointed.Contains(shape.Type) ? shape.Vertices?.Select(point => (double?)(point?.Length ?? 0)).DefaultIfEmpty().Min() : null,
            verdict: Severity.Refusal),
        Of<double?>("controls", "numbers in a handle", SketchRules.DrawsNothing, new NumberIn("numbers", Least: 2, Most: 2),
            shape => shape.Controls?.Values.SelectMany(at => new[] { at.In, at.Out }).OfType<double[]>()
                .Select(handle => (double?)handle.Length).Where(length => length != 2).FirstOrDefault(),
            verdict: Severity.Refusal),
    ];

    private static IReadOnlyList<FieldRow<DrawnShape>> Drawing { get; } =
    [
        Of<string?>("type", "kind", SketchRules.NamesNothing, new WordOf(ShapeKinds.All), shape => shape.Type, mustState: true,
            verdict: Severity.Refusal),
        Stated("min_x", "west edge", Boxes, shape => shape.MinX),
        Stated("min_z", "north edge", Boxes, shape => shape.MinZ),
        Stated("max_x", "east edge", Boxes, shape => shape.MaxX),
        Stated("max_z", "south edge", Boxes, shape => shape.MaxZ),
        Stated("center_x", "centre along x", Centred, shape => shape.CenterX),
        Stated("center_z", "centre along z", Centred, shape => shape.CenterZ),
        Stated("radius", "radius", Wide, shape => shape.Radius),
        Stated("vertices", "points", Pointed, shape => shape.Vertices),
        .. Paired,
        Of<double?>("vertices", "points", SketchRules.DrawsNothing, new NumberIn("points", Least: 3),
            shape => shape.Type == ShapeKinds.Polygon ? shape.Vertices?.Length : null),
        Of<double?>("vertices", "points", SketchRules.DrawsNothing, new NumberIn("points", Least: 2),
            shape => shape.Type == ShapeKinds.Polyline ? shape.Vertices?.Length : null),
        Of<double?>("radius", "radius", SketchRules.DrawsNothing, new NumberIn("blocks", Least: 0, Above: true),
            shape => Wide.Contains(shape.Type) ? shape.Radius : null),
        Of<double?>("radius_z", "second radius", SketchRules.DrawsNothing, new NumberIn("blocks", Least: 0, Above: true),
            shape => shape.Type == ShapeKinds.Ellipse ? shape.RadiusZ : null),
        Of<double?>("height", "height", SketchRules.DrawsNothing, new NumberIn("blocks", Least: 0, Above: true),
            shape => Standing.Contains(shape.Type) ? shape.Height : null),
        Of<double?>("vertices", "area", SketchRules.DrawsNoArea, new NumberIn("blocks", Least: 0, Above: true),
            shape => shape.Type == ShapeKinds.Polygon && shape.Vertices is { Length: >= 3 } ring ? Area(ring) : null),
        Of<double?>("", "area", SketchRules.DrawsNoArea, new NumberIn("blocks", Least: 0, Above: true),
            shape => Boxes.Contains(shape.Type) && shape is { MinX: { } west, MinZ: { } north, MaxX: { } east, MaxZ: { } south }
                && Rectangle.Spanning(west, north, east, south) is var box ? box.Width * box.Depth : null),
    ];

    /// <summary>Every checked field of a shape.</summary>
    public static IReadOnlyList<FieldRow<DrawnShape>> Rows { get; } =
    [
        .. Drawing,
        Of<double?>("height", "height", SketchRules.UnbuildableHeight, new NumberIn("blocks", Least: 0), shape => shape.Height),
        Of<double?>("floor", "floor", SketchRules.UnbuildableHeight, new NumberIn("blocks", Least: 0), shape => shape.Floor),
        Of<double?>("", "top", SketchRules.UnbuildableHeight, new NumberIn("blocks", Most: VoxelWorld.MaxHeight - 1),
            shape => Math.Floor(SketchSolids.Is(shape) ? SketchSolids.Top(shape) : (shape.Floor ?? 0) + (shape.Height ?? 0))),
        Of<string?>("height_mode", "height mode", SketchRules.OverrideMeasuresCleared, new WordOf([HeightModes.Level]),
            shape => shape.Override && shape.HeightMode?.ToLowerInvariant() is { } mode && HeightModes.All.Contains(mode) ? mode : null,
            verdict: Severity.Refusal, reason: "`override` clears the ground this mode is measured from"),
    ];

    /// <summary>Whether a shape is of a known kind and draws ground.</summary>
    public static bool Draws(SketchShape shape) => !Drawing.Any(row => row.Of(new DrawnShape(shape, "")).Any());

    private static FieldRow<DrawnShape, TValue> Of<TValue>(string field, string noun, string rule, FieldTakes<TValue> takes,
        Func<SketchShape, TValue> read, bool mustState = false, Severity? verdict = Severity.Complaint, string? reason = null) =>
        new("layout", field.Length == 0 ? Shape : $"{Shape}.{field}", noun, rule, verdict, takes,
            drawn => [drawn.At(field, read(drawn.Shape))], mustState, Reason: reason);

    private static FieldRow<DrawnShape, object?> Stated(string field, string noun, string[] kinds, Func<SketchShape, object?> read) =>
        new("layout", $"{Shape}.{field}", noun, SketchRules.DrawsNothing, Severity.Refusal, new AnyValue(),
            drawn => kinds.Contains(drawn.Shape.Type) ? [drawn.At(field, read(drawn.Shape))] : [], MustState: true);

    private static double Area(double[][] ring)
    {
        var twice = 0.0;
        for (var i = 0; i < ring.Length; i++)
        {
            var from = ring[i];
            var to = ring[(i + 1) % ring.Length];
            if (from.Length < 2 || to.Length < 2) return 0;
            twice += (from[0] * to[1]) - (to[0] * from[1]);
        }
        return Math.Abs(twice) / 2;
    }
}
