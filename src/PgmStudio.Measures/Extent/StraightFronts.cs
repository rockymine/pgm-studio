using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Measures;

/// <summary>One straight stretch of a coast that a middle zone meets.</summary>
/// <param name="Coast">Its row of land.</param>
/// <param name="Open">The longest row along it facing land across no zone.</param>
public sealed record StraightFront(ColumnRect Coast, Columns Open);

/// <summary>Reads how far the build zones between two teams cover the straight coasts they meet.</summary>
public static class StraightFronts
{
    /// <summary>Every straight stretch of coast a zone between two teams meets, or null where none does or ground joins the halves.</summary>
    public static IReadOnlyList<StraightFront>? Of(Space space)
    {
        var middle = Columns.Of(BuildZones.Pieces(space).Where(piece => BuildZones.Between(space, piece)).SelectMany(piece => piece));
        if (middle.IsEmpty || BuildZones.Front(space) is not { Joined: false } front) return null;
        var land = Extent.Land(space);
        var fronts = EdgeRun.Of(BlockEdge.Leaving(land, land.Contains)).Select(coast => (Land: coast.Inside, coast.Side))
            .Where(coast => front.Faces(coast.Side) && coast.Land.Strip(coast.Side, 1).Cells().Any(middle.Contains))
            .Select(coast => new StraightFront(coast.Land, Open(space, coast.Land, coast.Side))).ToList();
        return fronts.Count == 0 ? null : fronts;
    }

    private static Columns Open(Space space, ColumnRect coast, Side side) =>
        Columns.Where(coast.Strip(side, 1), column => !space.Zones.Zone.Contains(column)
                && Enumerable.Range(1, ZoneFront.CrossingGap).Any(steps => !Extent.Void(space, column.Toward(side, steps))))
            .Components().MaxBy(open => open.Count) ?? Columns.Empty;
}
