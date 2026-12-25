namespace PgmStudio.Vocabulary;

/// <summary>
/// What a sketch shape is drawn as. The word decides which of a shape's fields mean anything: a rectangle
/// reads its bounds, an ellipse its centre and radii, and a polygon and a polyline their <c>vertices</c>. The
/// solids read the footprint of the kind they are drawn as and stand in the block grid.
///
/// <para>Three parties spell them. The gate judges a shape's kind against this set and reports an unknown one
/// as <c>SK3</c>; the rasterizer switches on it to build a ring; and the canvas reads it to pick an icon and
/// to know whether a shape's points may be edited. A kind nothing here names draws no ground at all, so a
/// fourth spelling is a board that quietly loses a shape.</para>
/// </summary>
public static class ShapeKinds
{
    /// <summary>Bounds: <c>min_x</c>, <c>min_z</c>, <c>max_x</c>, <c>max_z</c>.</summary>
    public const string Rectangle = OutlineKinds.Rectangle;

    /// <summary>A centre and a radius, with a second radius and a turn where stated, rasterized as a 64-gon.</summary>
    public const string Ellipse = OutlineKinds.Ellipse;

    /// <summary>A closed ring of <c>vertices</c>, with optional Bézier <c>controls</c> per vertex.</summary>
    public const string Polygon = OutlineKinds.Polygon;

    /// <summary>An <b>open</b> chain of <c>vertices</c> and a <c>radius</c>: the band around the splined
    /// centreline is the footprint, and <c>stroke_edge</c> says how its two long edges vary along it.</summary>
    public const string Polyline = OutlineKinds.Polyline;

    /// <summary>A cuboid over a rectangle's bounds: <c>height</c> tall, turned by <c>turn</c>, tilted by
    /// <c>tilt</c>, bedded <c>sunk</c> blocks under its <c>floor</c>.</summary>
    public const string Box = "box";

    /// <summary>An upright cylinder over a centre and a radius, <c>height</c> tall.</summary>
    public const string Cylinder = "cylinder";

    /// <summary>A sphere over a centre and a radius, standing on its <c>floor</c>.</summary>
    public const string Sphere = "sphere";

    /// <summary>The four a canvas draws by tracing outline, in the order a picker offers them.</summary>
    public static readonly string[] Drawn = [Rectangle, Ellipse, Polygon, Polyline];

    /// <summary>The three that stand in the block grid, in the order a picker offers them.</summary>
    public static readonly string[] Solids = [Box, Cylinder, Sphere];

    /// <summary>Every kind a shape may name.</summary>
    public static readonly string[] All = [.. Drawn, .. Solids];

    /// <summary>The kind of outline a shape is drawn with: a solid's footprint, or the kind itself. A canvas
    /// draws, groups and hit-tests a solid as the footprint it reads.</summary>
    public static string Footprint(string kind) => kind switch
    {
        Box => Rectangle,
        Cylinder or Sphere => Ellipse,
        _ => kind,
    };
}
