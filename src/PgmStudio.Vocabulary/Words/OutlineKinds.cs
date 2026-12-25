namespace PgmStudio.Vocabulary;

/// <summary>What a stated outline is drawn as; the word decides which fields of a <see cref="StatedOutline"/> are read.</summary>
public static class OutlineKinds
{
    /// <summary>One spot, the first of <c>vertices</c>.</summary>
    public const string Point = "point";

    /// <summary>The bounds <c>min_x</c>, <c>min_z</c>, <c>max_x</c> and <c>max_z</c>.</summary>
    public const string Rectangle = "rectangle";

    /// <summary>A closed ring of three or more <c>vertices</c>, with a handle in <c>controls</c> where an edge curves.</summary>
    public const string Polygon = "polygon";

    /// <summary>A centre, a <c>radius</c>, a <c>radius_z</c> where the second one differs, and a <c>turn</c>.</summary>
    public const string Ellipse = "ellipse";

    /// <summary>An open chain of two or more <c>vertices</c> and the <c>radius</c> to each side of it.</summary>
    public const string Polyline = "polyline";

    /// <summary>Every kind.</summary>
    public static readonly string[] All = [Point, Rectangle, Polygon, Ellipse, Polyline];
}
