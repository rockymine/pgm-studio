using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>A gap of void straight out from one side of a room.</summary>
/// <param name="Room">The room.</param>
/// <param name="Over">The columns of void, from the room outwards.</param>
/// <param name="TowardFront">Whether the nearest enemy spawn lies on that side.</param>
public sealed record RoomGap(StatedRoom Room, Columns Over, bool TowardFront);

/// <summary>The gaps between the rooms of the board and the land past them.</summary>
public static class RoomGaps
{
    /// <summary>The most blocks of land between a room and its gap toward the front.</summary>
    public const int LandBefore = 10;

    /// <summary>The widest gap looked over, in blocks.</summary>
    public const int Look = 32;

    /// <summary>The narrowest gap at each authored room, three blocks along it or more, or null without a board reading.</summary>
    public static IReadOnlyList<RoomGap>? Of(Space space, string word, bool towardFront)
    {
        if (RegionCount.Of(space, BoardRegions.Island) is not { } islands) return null;
        var land = space.Once("land of the board", () => islands.Aggregate(Columns.Empty, (all, island) => all.Union(island.Columns)));
        var zone = Columns.Of(space.Zones.Zone.Select(cell => (Column)cell))
            .Union(Columns.Of((space.Stated.WaterLanes?.Rects ?? []).SelectMany(lane => lane.Cells()).Select(cell => (Column)cell)));
        return
        [
            .. StatedRoom.All(space).Where(room => room.Word == word && room.Piece.Image == 0)
                .Select(room => Gaps(room, land, zone, room.Facing(space)).Where(gap => gap.TowardFront == towardFront).MinBy(gap => gap.Over.Count)).OfType<RoomGap>(),
        ];
    }

    private static IEnumerable<RoomGap> Gaps(StatedRoom room, Columns land, Columns zone, Side? facing) =>
        BlockEdge.Leaving(room.Columns, room.Columns.Contains).GroupBy(edge => edge.Side).SelectMany(side =>
        {
            var gaps = side.Select(edge => (Along: side.Key.AlongX() ? edge.Inside.X : edge.Inside.Z, Over: Out(edge, room.Columns, land, side.Key == facing ? LandBefore : 0)))
                .Where(gap => gap.Over is not null).ToList();
            var lines = gaps.Select(gap => gap.Along).ToHashSet();
            return gaps.Where(gap => lines.Contains(gap.Along - 1) && lines.Contains(gap.Along + 1) && !gap.Over!.Overlaps(zone))
                .Select(gap => new RoomGap(room, gap.Over!, side.Key == facing));
        });

    private static Columns? Out(BlockEdge edge, Columns room, Columns land, int landBefore)
    {
        var ahead = ColumnRect.FromSize(edge.Inside.X, edge.Inside.Z, 1, 1).Strip(edge.Side, landBefore + Look + 2).Cells().OrderBy(edge.Inside.StepsTo).ToList();
        var before = ahead.TakeWhile(land.Contains).Count();
        var over = ahead.Skip(before).TakeWhile(column => !land.Contains(column)).ToList();
        return before > landBefore || over.Count > Look || over.Any(room.Contains) ? null : Columns.Of(over);
    }
}
