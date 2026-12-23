using PgmStudio.Build.Sketch;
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

    private static readonly string[] Rings = [ShapeKinds.Polygon, ShapeKinds.Lasso];
    private static readonly string[] Round = [ShapeKinds.Circle, ShapeKinds.Polyline, ShapeKinds.Cylinder, ShapeKinds.Sphere];
    private static readonly string[] Boxes = [ShapeKinds.Rectangle, ShapeKinds.Box];
    private static readonly string[] Standing = [ShapeKinds.Box, ShapeKinds.Cylinder];

    /// <summary>The fields without which a shape draws no ground.</summary>
    private static IReadOnlyList<FieldRow<DrawnShape>> Drawing { get; } =
    [
        Of<string?>("type", "kind", SketchRules.NamesNothing, new WordOf(ShapeKinds.All), shape => shape.Type, mustState: true),
        Of<double?>("vertices", "points", SketchRules.DrawsNothing, new NumberIn("points", Least: 3),
            shape => Rings.Contains(shape.Type) ? shape.Vertices?.Length ?? 0 : null),
        Of<double?>("vertices", "points", SketchRules.DrawsNothing, new NumberIn("points", Least: 2),
            shape => shape.Type == ShapeKinds.Polyline ? shape.Vertices?.Length ?? 0 : null),
        Of<double?>("radius", "radius", SketchRules.DrawsNothing, new NumberIn("blocks", Least: 0, Above: true),
            shape => Round.Contains(shape.Type) ? shape.Radius ?? 0 : null),
        Of<double?>("height", "height", SketchRules.DrawsNothing, new NumberIn("blocks", Least: 0, Above: true),
            shape => Standing.Contains(shape.Type) ? shape.Height : null),
        Of<double?>("vertices", "area", SketchRules.DrawsNoArea, new NumberIn("blocks", Least: 0, Above: true),
            shape => Rings.Contains(shape.Type) && shape.Vertices is { Length: >= 3 } ring ? Area(ring) : null),
        Of<double?>("", "area", SketchRules.DrawsNoArea, new NumberIn("blocks", Least: 0, Above: true),
            shape => Boxes.Contains(shape.Type)
                ? Math.Abs(((shape.MaxX ?? 0) - (shape.MinX ?? 0)) * ((shape.MaxZ ?? 0) - (shape.MinZ ?? 0))) : null),
    ];

    /// <summary>Every checked field of a shape.</summary>
    public static IReadOnlyList<FieldRow<DrawnShape>> Rows { get; } =
    [
        .. Drawing,
        Of<double?>("height", "height", SketchRules.UnbuildableHeight, new NumberIn("blocks", Least: 0), shape => shape.Height),
        Of<double?>("floor", "floor", SketchRules.UnbuildableHeight, new NumberIn("blocks", Least: 0), shape => shape.Floor),
        Of<double?>("", "top", SketchRules.UnbuildableHeight, new NumberIn("blocks", Most: SketchLayoutCheck.WorldHeight - 1),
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

    // The area a ring encloses. Zero says its vertices are collinear, however many there are.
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
