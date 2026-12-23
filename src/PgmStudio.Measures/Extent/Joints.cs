using PgmStudio.Geom;

namespace PgmStudio.Measures;

/// <summary>How large the side is that two rectangles share, and what lies along it and behind it.</summary>
public static class Joints
{
    /// <summary>The columns both rectangles cover.</summary>
    public static int Overlap(ColumnRect one, ColumnRect other) => one.Intersect(other)?.Area ?? 0;

    /// <summary>The share of the shorter facing side that both have in common, or null where none abuts.</summary>
    public static double? Shared(ColumnRect one, ColumnRect other) =>
        ShapeRelation.SharedEdge(one, other) is { } edge
            ? (double)edge.Span.Length / Math.Min(one.Along(edge.Side).Length, other.Along(edge.Side).Length) : null;

    /// <summary>How many of the ridges run along <paramref name="side"/>, each told by whether it runs along x.</summary>
    public static int RidgesAlong(Side side, params IReadOnlyList<bool> alongX) => alongX.Count(ridge => ridge == side.AlongX());

    /// <summary>The length of <paramref name="rect"/> along <paramref name="side"/>, in blocks.</summary>
    public static int Length(ColumnRect rect, Side side) => rect.Along(side).Length;

    /// <summary>How far <paramref name="rect"/> reaches back from <paramref name="side"/>, in blocks.</summary>
    public static int Depth(ColumnRect rect, Side side) => rect.Across(side).Length;
}
