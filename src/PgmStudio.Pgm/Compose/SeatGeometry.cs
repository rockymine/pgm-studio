using PgmStudio.Geom;
using PgmStudio.Pgm.Shapes;

namespace PgmStudio.Pgm.Compose;

/// <summary>The rect and edge arithmetic the seat step reads: building a neighbour's rect from a seat,
/// projecting seated boxes onto an edge, clearance tests, and the hub joint each dock records.</summary>
public static class SeatGeometry
{
    /// <summary>The rect of a box seated at <paramref name="seat"/> on the hub edge, reaching outward from it.</summary>
    internal static ColumnRect NeighbourRect(Side edge, int seat, int depth, int along, ColumnRect hub)
    {
        int hx = hub.MinX, hz = hub.MinZ, hw = hub.Width, hh = hub.Depth;
        return edge switch
        {
            Side.North => ColumnRect.FromSize(hx + seat, hz - depth, along, depth),
            Side.South => ColumnRect.FromSize(hx + seat, hz + hh, along, depth),
            Side.West => ColumnRect.FromSize(hx - depth, hz + seat, depth, along),
            _ => ColumnRect.FromSize(hx + hw, hz + seat, depth, along),
        };
    }

    /// <summary>The along stretch of <paramref name="edge"/> a seated box keeps clear, or null where it lies too far out.</summary>
    internal static EdgeInterval? ProjectOntoEdge(Side edge, ColumnRect hub, int depth, ColumnRect seated, int separationCells)
    {
        int hx = hub.MinX, hz = hub.MinZ, hw = hub.Width, hh = hub.Depth;
        int bx0 = seated.MinX, bz0 = seated.MinZ, bx1 = seated.MinX + seated.Width, bz1 = seated.MinZ + seated.Depth;
        var (perpNear, aStart, aEnd) = edge switch
        {
            Side.North => (bz0 - separationCells < hz && hz - depth < bz1 + separationCells, bx0 - hx, bx1 - hx),
            Side.South => (bz0 - separationCells < hz + hh + depth && hz + hh < bz1 + separationCells, bx0 - hx, bx1 - hx),
            Side.West => (bx0 - separationCells < hx && hx - depth < bx1 + separationCells, bz0 - hz, bz1 - hz),
            _ => (bx0 - separationCells < hx + hw + depth && hx + hw < bx1 + separationCells, bz0 - hz, bz1 - hz),   // East
        };
        return perpNear ? new EdgeInterval(edge, aStart, aEnd - aStart) : null;
    }

    /// <summary>Whether two rects lie within <paramref name="separationCells"/> cells of each other, corners included.</summary>
    internal static bool TooClose(ColumnRect first, ColumnRect second, int separationCells) =>
        ShapeRelation.Of(first, second).NearerThan(separationCells);

    /// <summary>Two plan-cell rects overlap iff they intersect on both axes (abutment is not overlap).</summary>
    internal static bool Overlap(ColumnRect first, ColumnRect second) => ShapeRelation.Of(first, second).Overlaps;

    /// <summary>The hub↔neighbour joint over a ready-made <paramref name="shared"/> stretch (the abutment of an
    /// overhanging dock), giving the consumer <paramref name="laneWidth"/> across it — the consumer's selection, not
    /// the hub's published capacity (<see cref="BoxJoint.Width"/>).</summary>
    internal static BoxJoint HubJointFrom(string hubId, string nbId, EdgeInterval shared, int laneWidth) =>
        new(hubId, nbId, shared, laneWidth);

    /// <summary>The hub's box edge facing <paramref name="side"/> — the (u, v) outward direction mapped through
    /// the <see cref="Frame"/> to a box-local edge (min-z North, max-z South, min-x West, max-x East).</summary>
    internal static Side SideEdge(Frame frame, UnitSide side)
    {
        var (du, dv) = side switch
        {
            UnitSide.Front => (-1.0, 0.0),
            UnitSide.Back => (1.0, 0.0),
            UnitSide.Left => (0.0, -1.0),
            _ => (0.0, 1.0),                                          // East
        };
        var (ox, oz) = frame.ToPoint(0, 0);
        var (px, pz) = frame.ToPoint(du, dv);
        double dx = px - ox, dz = pz - oz;
        if (dz < 0) return Side.North;
        if (dz > 0) return Side.South;
        return dx < 0 ? Side.West : Side.East;
    }
}
