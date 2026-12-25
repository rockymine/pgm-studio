namespace PgmStudio.Vocabulary;

/// <summary>What a ground shape is drawn as: an outline, or a solid that stands in the block grid.</summary>
public static class ShapeKinds
{
    /// <summary>Bounds: <c>min_x</c>, <c>min_z</c>, <c>max_x</c>, <c>max_z</c>.</summary>
    public const string Rectangle = OutlineKinds.Rectangle;

    /// <summary>A centre and a radius, with a second radius and a turn where stated, rasterized as a 64-gon.</summary>
    public const string Ellipse = OutlineKinds.Ellipse;

    /// <summary>A closed ring of <c>vertices</c>, with optional Bézier <c>controls</c> per vertex.</summary>
    public const string Polygon = OutlineKinds.Polygon;

    /// <summary>An open line of <c>vertices</c> and a <c>radius</c>, its reach to each side.</summary>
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
