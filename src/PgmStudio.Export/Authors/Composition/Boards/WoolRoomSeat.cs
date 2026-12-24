using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>Seats a wool room so that the free block and the redstone line before each door lie on the room's own ground.</summary>
internal static class WoolRoomSeat
{
    private const int LineRoom = WoolRoomCriteria.LineRoomLeast - RoomFrames.DefaultGap;

    /// <summary>The rectangles with every wool room pushed back from its lanes, and by its id where each room stands with its size as composed.</summary>
    /// <param name="rects">The board's rectangles in blocks.</param>
    /// <param name="fold">The board's symmetry.</param>
    public static (IReadOnlyList<BoardRect> Rects, IReadOnlyDictionary<string, ColumnRect> Composed) Seated(IReadOnlyList<BoardRect> rects, Fold fold)
    {
        var seated = rects.ToList();
        var composed = new Dictionary<string, ColumnRect>();
        for (var at = 0; at < seated.Count; at++)
        {
            if (seated[at].Role != PieceRoles.WoolRoom) continue;
            var others = seated.Where((_, other) => other != at).Select(rect => rect.Rect).ToList();
            var doors = others.Select(other => ShapeRelation.SharedEdge(seated[at].Rect, other)).OfType<EdgeSpan>().Select(opening => opening.Side).ToHashSet();
            var moved = seated[at].Rect;
            foreach (var back in doors.Select(door => door.Opposite()).Where(back => !doors.Contains(back)))
            {
                var room = seated[at].Rect;
                var pushed = room.Grown(back, LineRoom);
                if (!KeepsNeighbours(room, pushed, others, fold)) continue;
                seated[at] = seated[at] with { Rect = pushed };
                moved = moved.Grown(back, LineRoom).Grown(back.Opposite(), -LineRoom);
            }
            composed[seated[at].Id] = moved;
        }
        return (seated, composed);
    }

    /// <summary>The house on a seated room's piece, clear of the line before each door where the least walled house still fits.</summary>
    public static ColumnRect House(ColumnRect piece, IReadOnlyList<EdgeSpan> openings) =>
        openings.Select(opening => opening.Side).Distinct().Aggregate(piece.Grown(-RoomFrames.DefaultGap), (house, side) =>
            house.Grown(side, -LineRoom) is var shorter && shorter.ShortSide < RoomFrames.MinSpan(walled: true) ? house : shorter);

    private static bool KeepsNeighbours(ColumnRect room, ColumnRect pushed, IReadOnlyList<ColumnRect> others, Fold fold)
    {
        return fold.Frames.All(image => others.Select(image.ToMap).All(other => Kept(ShapeRelation.Of(room, other), ShapeRelation.Of(pushed, other))))
            && fold.Frames.Skip(1).All(image => Kept(ShapeRelation.Of(room, image.ToMap(room)), ShapeRelation.Of(pushed, image.ToMap(pushed))));

        static bool Kept(ShapeRelation before, ShapeRelation after) => before.Contact == after.Contact && after.Contact != ShapeContact.Overlap;
    }
}
