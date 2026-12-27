using PgmStudio.Geom;

namespace PgmStudio.Measures;

/// <summary>How large the side is that two rectangles share, and what lies along it.</summary>
public static class Joints
{
    /// <summary>The columns both rectangles cover.</summary>
    public static int Overlap(ColumnRect one, ColumnRect other) => one.Intersect(other)?.Area ?? 0;

    /// <summary>The columns both pieces cover.</summary>
    public static int Overlap(StatedRect one, StatedRect other) =>
        one.Covers is null && other.Covers is null ? Overlap(one.Rect, other.Rect)
            : (one.Covers ?? Columns.Of(one.Rect)).Intersect(other.Covers ?? Columns.Of(other.Rect)).Count;

    /// <summary>The share of the shorter facing side that both have in common, or null where none abuts.</summary>
    public static double? Shared(ColumnRect one, ColumnRect other) =>
        ShapeRelation.Seam(one, other) is { } edge
            ? (double)edge.Span.Length / Math.Min(one.Along(edge.Side).Length, other.Along(edge.Side).Length) : null;

    /// <summary>How many of the ridges run along <paramref name="side"/>, each told by whether it runs along x.</summary>
    public static int RidgesAlong(Side side, params IReadOnlyList<bool> alongX) => alongX.Count(ridge => ridge == side.AlongX());
}
