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

    private static readonly string[] Standing = [ShapeKinds.Box, ShapeKinds.Cylinder];

    private static readonly OutlineUse Drawn = new("layout", Shape, ShapeKinds.All, SketchRules.NamesNothing, SketchRules.DrawsNothing, Severity.Complaint,
        Rough: [ShapeKinds.Polyline]);

    /// <summary>The rows a shape has to pass before anything may walk its points and handles.</summary>
    internal static IReadOnlyList<FieldRow<DrawnShape>> Paired { get; } = OutlineFields.Paired<DrawnShape>(Drawn, Outlines);

    private static IReadOnlyList<FieldRow<DrawnShape>> Drawing { get; } =
    [
        .. OutlineFields.Rows<DrawnShape>(Drawn, Outlines),
        Of<double?>("height", "height", SketchRules.DrawsNothing, new NumberIn("blocks", Least: 0, Above: true),
            shape => Standing.Contains(shape.Type) ? shape.Height : null),
        Of<double?>("vertices", "area", SketchRules.DrawsNoArea, new NumberIn("blocks", Least: 0, Above: true),
            shape => shape.Type == ShapeKinds.Polygon && shape.Vertices is { Length: >= 3 } ring ? Area(ring) : null),
        Of<double?>("", "area", SketchRules.DrawsNoArea, new NumberIn("blocks", Least: 0, Above: true),
            shape => OutlineFields.Boxes.Contains(shape.Type) && shape is { MinX: { } west, MinZ: { } north, MaxX: { } east, MaxZ: { } south }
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
        Of<string?>("ends", "ends", RequestRules.Unreadable, new WordOf([.. OutlineReader.LineEndsNamed.Keys]), shape => shape.Ends, verdict: Severity.Refusal),
        Of<string?>("ends", "ends", RequestRules.Unread, new TextThat("the ends of a `polyline`", _ => false),
            shape => shape.Type == ShapeKinds.Polyline ? null : shape.Ends),
        Of<string?>("seed", "seed", RequestRules.Unread, new TextThat("the seed of a polyline with `sides`", _ => false),
            shape => shape.Sides is null ? shape.Seed?.ToString() : null),
        Of<string?>("rough", "rough edge", RequestRules.Unreadable, new TextThat("the edge of open ground: a line with `sides`, with a `role` or that encloses keeps an even one", _ => false),
            shape => shape is { Rough: not null } and ({ Sides: not null } or { Role: not null } or { Operation: ShapeOperations.Enclose }) ? "rough" : null, verdict: Severity.Refusal),
    ];

    /// <summary>Whether a shape is of a known kind and draws ground.</summary>
    public static bool Draws(SketchShape shape) => !Drawing.Any(row => row.Of(new DrawnShape(shape, "")).Any());

    private static IEnumerable<OutlineAt> Outlines(DrawnShape drawn) => [new(drawn.Shape, drawn.Where, drawn.Named, drawn.Subjects)];

    private static FieldRow<DrawnShape, TValue> Of<TValue>(string field, string noun, string rule, FieldTakes<TValue> takes,
        Func<SketchShape, TValue> read, Severity? verdict = Severity.Complaint, string? reason = null) =>
        new("layout", field.Length == 0 ? Shape : $"{Shape}.{field}", noun, rule, verdict, takes,
            drawn => [drawn.At(field, read(drawn.Shape))], Reason: reason);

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
