using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>Seats the wool rooms of a team with the redstone line before each door on the room's own ground.</summary>
public static class WoolRoomSeat
{
    /// <summary>The blocks a room takes at its back for the line at its door.</summary>
    public const int BackRow = WoolRoomCriteria.LineRoomLeast - RoomFrames.DefaultGap;

    /// <summary>The unit with each wool room's back row, or null where <paramref name="refused"/> has no space for its line.</summary>
    /// <param name="unit">The team's ground where it lies on the board, in cells.</param>
    /// <param name="fold">The board's symmetry.</param>
    /// <param name="cell">The blocks of a cell.</param>
    /// <param name="refused">The id of the room that has no space, or null.</param>
    public static TeamUnit? Seat(TeamUnit unit, Fold fold, int cell, out string? refused)
    {
        refused = null;
        var seated = unit.Rects.ToList();
        for (var at = 0; at < seated.Count; at++)
        {
            if (seated[at].Role != PieceRoles.WoolRoom) continue;
            var room = Blocks(seated[at], cell);
            var others = seated.Where((_, other) => other != at).Select(rect => Blocks(rect, cell)).ToList();
            var openings = others.Select(other => ShapeRelation.SharedEdge(room, other)).OfType<EdgeSpan>().ToList();
            if (openings.Select(opening => opening.Side).Distinct().ToList() is [var door] && StaysApart(room, room.Grown(door.Opposite(), BackRow), others, fold))
                seated[at] = seated[at] with { Back = door.Opposite() };
            else if (Shortened(room, openings).ShortSide < LeastHouse)
            {
                refused = seated[at].Id;
                return null;
            }
        }
        return unit with { Rects = seated };
    }

    /// <summary>The house on a room's piece, clear of each door's line where a walled house still fits.</summary>
    public static ColumnRect House(ColumnRect piece, IReadOnlyList<EdgeSpan> openings) =>
        Shortened(piece, openings) is var house && house.ShortSide < LeastHouse ? piece.Grown(-RoomFrames.DefaultGap) : house;

    /// <summary>A rectangle of cells in blocks, with the back row of <paramref name="back"/>.</summary>
    public static ColumnRect Blocks(ColumnRect cells, Side? back, int cell) =>
        back is { } side ? cells.Scaled(cell).Grown(side, BackRow) : cells.Scaled(cell);

    private static int LeastHouse => RoomFrames.MinSpan(walled: true);

    private static ColumnRect Blocks(UnitRect rect, int cell) => Blocks(rect.Rect, rect.Back, cell);

    private static ColumnRect Shortened(ColumnRect piece, IReadOnlyList<EdgeSpan> openings) =>
        openings.Select(opening => opening.Side).Distinct().Aggregate(piece.Grown(-RoomFrames.DefaultGap), (house, side) => house.Grown(side, -BackRow));

    private static bool StaysApart(ColumnRect room, ColumnRect grown, IReadOnlyList<ColumnRect> others, Fold fold)
    {
        return fold.Frames.All(image => others.Select(image.ToMap).All(other => Same(ShapeRelation.Of(room, other), ShapeRelation.Of(grown, other))))
            && fold.Frames.Skip(1).All(image => Same(ShapeRelation.Of(room, image.ToMap(room)), ShapeRelation.Of(grown, image.ToMap(grown))));

        static bool Same(ShapeRelation before, ShapeRelation after) => before.Contact == after.Contact && after.Contact != ShapeContact.Overlap;
    }
}
