using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>How long a lane is and how wide at its narrowest.</summary>
/// <param name="Lane">The lane.</param>
/// <param name="Length">The blocks of the shortest walk through it to the wool room.</param>
/// <param name="Width">The blocks of the shortest cut that closes it, or null.</param>
/// <param name="Narrowest">The columns of that cut.</param>
public sealed record LaneSize(BoardRegion Lane, int Length, double? Width, Columns Narrowest);

/// <summary>Reads the size of the lanes to the wool rooms.</summary>
public static class LaneSizes
{
    /// <summary>How near the room no cut is taken, as a share of its length.</summary>
    public const double DoorShare = 0.7;

    /// <summary>The size of every lane, or null where the space holds no board reading.</summary>
    public static IReadOnlyList<LaneSize>? Of(Space space) =>
        RegionCount.Of(space, BoardRegions.Lane) is { } lanes ? space.Once(nameof(LaneSizes), () => Sizes(space, lanes)) : null;

    private static IReadOnlyList<LaneSize> Sizes(Space space, IReadOnlyList<BoardRegion> lanes)
    {
        var all = lanes.Aggregate(Columns.Empty, (land, lane) => land.Union(lane.Columns));
        return [.. lanes.Where(lane => lane.Edges.Count > 0).Select(lane => Size(space, lane, all))];
    }

    private static LaneSize Size(Space space, BoardRegion lane, Columns all)
    {
        var door = Columns.Of(lane.Edges.Select(edge => edge.Inside));
        var entered = lane.Entered ?? [];
        var island = RegionCount.Of(space, BoardRegions.Island)!.First(island => island.Columns.Overlaps(lane.Columns)).Columns;
        var open = Columns.Of(lane.Edges.Concat(entered).Select(edge => edge.Outside));
        var closed = Columns.Of(BlockEdge.Leaving(lane.Columns, column =>
            lane.Columns.Contains(column) || all.Contains(column) || open.Contains(column)).Select(edge => edge.Outside));
        var room = island.Except(all).Except(closed).Reached(lane.Edges.Select(edge => edge.Outside));
        var begins = Begins(space, lane, Columns.Of(entered.Select(edge => edge.Inside)));
        var far = begins ?? Columns.Of([lane.Columns.MaxBy(door.DistanceTo)]);
        var way = Cells.ShortestWay(far, door, lane.Columns);
        var others = all.Except(lane.Columns);
        var ground = island.Except(others).Except(closed).Filled();
        bool Closes(StraightCut cut) =>
            !cut.Columns.Overlaps(room) && !others.Contains(cut.From) && !others.Contains(cut.To) && !ground.Joins(room, far, cut.Columns);
        var cuts = begins is null ? [] : way.Select((column, place) => (Left: way.Count - place,
                Cut: StraightCut.Through(column, ground, lane.Columns.Bounds.LongSide).FirstOrDefault(Closes)))
            .Where(place => place.Cut is not null).ToList();
        var narrowest = (cuts.Where(place => place.Left >= DoorShare * place.Cut!.Length).Select(place => place.Cut).MinBy(cut => cut!.Length) ?? cuts.FirstOrDefault().Cut)
            ?.Squared(ground, Closes);
        var length = way.Zip(way.Skip(1), (one, next) => one.DistanceTo(next)).Sum() + 1;
        return new LaneSize(lane, (int)Math.Round(length), narrowest?.Length, narrowest?.Columns ?? Columns.Empty);
    }

    private static Columns? Begins(Space space, BoardRegion lane, Columns open)
    {
        Columns Beside(Columns other) => Columns.Of(BlockEdge.Leaving(lane.Columns, column => !other.Contains(column)).Select(edge => edge.Inside));
        Columns Of(string word) => RegionCount.Of(space, word)!.Aggregate(Columns.Empty, (land, region) => land.Union(region.Columns));
        return new[] { open, Of(BoardRegions.FrontLine).Intersect(lane.Columns), Beside(Of(BoardRegions.IsolationCut)) }
            .FirstOrDefault(found => !found.IsEmpty);
    }
}
