namespace PgmStudio.Vocabulary;

/// <summary>The shape a place is drawn as: a planning point, or a rectangle, polygon or polyline of the sketch.</summary>
public static class PlaceShapes
{
    /// <summary>One point, a mark for planning that the sketch never builds.</summary>
    public const string Point = "point";

    /// <summary>A rectangle, between two corners.</summary>
    public const string Rectangle = ShapeKinds.Rectangle;

    /// <summary>A closed polygon of three points or more.</summary>
    public const string Polygon = ShapeKinds.Polygon;

    /// <summary>An open polyline of two points or more.</summary>
    public const string Polyline = ShapeKinds.Polyline;

    /// <summary>Every shape.</summary>
    public static readonly string[] All = [Point, Rectangle, Polygon, Polyline];

    /// <summary>The fewest points <paramref name="shape"/> takes, and the most; null where it is no shape.</summary>
    public static (int Least, int Most)? Points(string? shape) => shape switch
    {
        Point => (1, 1),
        Rectangle => (2, 2),
        Polygon => (3, int.MaxValue),
        Polyline => (2, int.MaxValue),
        _ => null,
    };
}
