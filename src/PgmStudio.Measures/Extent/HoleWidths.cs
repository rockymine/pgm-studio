using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>The narrowest straight way over each hole of the board reading.</summary>
public static class HoleWidths
{
    /// <summary>The shortest way along an axis over each authored hole, rooms left out, or null without a board reading.</summary>
    public static IReadOnlyList<(BoardRegion Hole, Columns Way)>? Narrowest(Space space)
    {
        if (RegionCount.Of(space, BoardRegions.Hole) is not { } holes) return null;
        var land = RegionCount.Of(space, BoardRegions.Island)!.Aggregate(Columns.Empty, (all, island) => all.Union(island.Columns));
        var rooms = space.Standing!.Rooms;
        return
        [
            .. RegionCount.Authored(space, holes).Where(hole => !BlockEdge.Leaving(hole.Columns, column => land.Contains(column) || hole.Columns.Contains(column)).Any())
                .Select(hole => (Hole: hole, Ways: Ways(hole.Columns, land)))
                .Where(hole => hole.Ways.Count > 0)
                .Select(hole => (hole.Hole, Way: hole.Ways.Where(way => way.Count == hole.Ways.Min(other => other.Count)).FirstOrDefault(way => !way.Grown(1, Neighbours.Four).Overlaps(rooms))))
                .Where(hole => hole.Way is not null).Select(hole => (hole.Hole, hole.Way!)),
        ];
    }

    private static List<Columns> Ways(Columns hole, Columns land) =>
    [
        .. BlockEdge.Leaving(hole, column => !land.Contains(column)).Where(edge => edge.Side is Side.West or Side.North)
            .Select(edge => Across(edge, hole)).Where(way => land.Contains(way.End)).Select(way => way.Over),
    ];

    private static (Columns Over, Column End) Across(BlockEdge from, Columns hole)
    {
        var (x, z) = from.Side.Inward();
        var over = new List<Column>();
        var at = from.Inside;
        for (; hole.Contains(at); at = at.Shifted(x, z)) over.Add(at);
        return (Columns.Of(over), at);
    }
}
