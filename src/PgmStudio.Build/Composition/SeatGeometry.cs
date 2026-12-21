using PgmStudio.Geom;
using PgmStudio.Build.Composition.Shapes;

namespace PgmStudio.Build.Composition;

/// <summary>The rect and edge arithmetic the seat step reads: building a neighbour's rect from a seat,
/// projecting seated boxes onto an edge, clearance tests, and the hub joint each dock records.</summary>
public static class SeatGeometry
{
    /// <summary>The rect of a box seated at <paramref name="seat"/> on the hub edge, reaching outward from it.</summary>
    internal static ColumnRect NeighbourRect(Side edge, int seat, int depth, int along, ColumnRect hub) =>
        Frame.OfSide(hub, edge).ToMap(ColumnRect.FromSize(seat, 0, along, depth));

    /// <summary>The along stretch of <paramref name="edge"/> a seated box keeps clear, or null where it lies too far out.</summary>
    internal static EdgeSpan? ProjectOntoEdge(Side edge, ColumnRect hub, int depth, ColumnRect seated, int separationCells)
    {
        var onEdge = Frame.OfSide(hub, edge).ToLocal(seated);
        return onEdge.Z.Shared(new Span(0, depth)) > -separationCells ? new EdgeSpan(edge, onEdge.X) : null;
    }

    /// <summary>Whether two rects lie within <paramref name="separationCells"/> cells of each other, corners included.</summary>
    internal static bool TooClose(ColumnRect first, ColumnRect second, int separationCells) =>
        ShapeRelation.Of(first, second).NearerThan(separationCells);

    /// <summary>Two plan-cell rects overlap iff they intersect on both axes (abutment is not overlap).</summary>
    internal static bool Overlap(ColumnRect first, ColumnRect second) => ShapeRelation.Of(first, second).Overlaps;

    /// <summary>The joint from the hub to a neighbour over a given shared stretch, with the lane width granted.</summary>
    internal static BoxJoint HubJointFrom(string hubId, string nbId, EdgeSpan shared, int laneWidth) =>
        new(hubId, nbId, shared, laneWidth);

    /// <summary>The hub's box edge facing <paramref name="side"/> of a unit laid in <paramref name="frame"/>.</summary>
    internal static Side SideEdge(Frame frame, UnitSide side) => (side switch
    {
        UnitSide.Front => Side.North,
        UnitSide.Back => Side.South,
        UnitSide.Left => Side.West,
        _ => Side.East,
    }).Turned(frame.Turn);
}
