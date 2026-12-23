using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The doors of a room and the floor a goal stands over, read off the build record.</summary>
public static class RoomFloor
{
    /// <summary>The widest floor read under a goal, in blocks along either axis.</summary>
    public const int Widest = 32;

    /// <summary>Each door of a room: the place between its walls, and the open column a player steps out to.</summary>
    public static IReadOnlyList<(WalkPlace Door, Column Out)> Doors(WorldProvenance record, WalkGround ground, Subject room)
    {
        var blocks = room.BlocksIn(record);
        var floors = blocks.Keys.Where(ground.Stacks.ContainsKey).SelectMany(cell => ground.Stacks[cell])
            .Where(place => record.BlockAt(place.X, place.Y - 1, place.Z)?.Piece == room.Piece).ToList();
        if (floors.Count == 0) return [];
        var frame = ColumnRect.Around(blocks.Keys);
        var lowest = floors.Min(place => place.Y);
        return
        [
            .. floors.Where(place => Step.IsWalked(place.Y - lowest))
                .Where(place => blocks[place.Cell].Highest > place.Y + Walk.Headroom)
                .SelectMany(place => ((Column)place.Cell).Beside()
                    .Where(near => Open(record, near, place.Y) && Leaves(place, near))
                    .Select(near => (place, near))),
        ];

        bool Leaves(WalkPlace place, Column near)
        {
            var outward = new BlockEdge(place.Cell, near).Side;
            return BetweenWalls(place.Cell, outward, place.Y) && !BetweenWalls(near, outward, place.Y) && !Walled(near, outward, place.Y);
        }

        bool BetweenWalls(Column cell, Side outward, int y) => Walled(cell, outward.Turned(Turn.Clockwise), y) && Walled(cell, outward.Turned(Turn.Anticlockwise), y);

        bool Walled(Column cell, Side toward, int y)
        {
            for (; frame.Contains(cell); cell = cell.Toward(toward))
                if (Enumerable.Range(y, Walk.Headroom).Any(height => record.BlockAt(cell.X, height, cell.Z)?.Piece == room.Piece)) return true;
            return false;
        }
    }

    /// <summary>The rectangle of level ground of one piece round a column, or null where it is no rectangle.</summary>
    public static ColumnRect? Under(WorldProvenance record, Column from)
    {
        if (Top(record, from) is not { } start) return null;
        var frame = ColumnRect.FromSize(from.X, from.Z, 1, 1).Grown(Widest);
        var floor = Columns.Where(frame, column => Top(record, column) == start).Reached([from]);
        var bounds = floor.Bounds;
        if (frame.Grown(-1).Intersect(bounds) != bounds) return null;
        return floor.Count == bounds.Area ? bounds : null;
    }

    private static bool Open(WorldProvenance record, Column cell, int y) =>
        Enumerable.Range(y, Walk.Headroom).All(height => record.BlockAt(cell.X, height, cell.Z) is null or { Piece.Kind: PieceKinds.Snow });

    private static (PieceId Owner, int Top)? Top(WorldProvenance record, Column cell) =>
        record.StackAt(cell.X, cell.Z)
            .Where(held => held.Piece.OfTheGround)
            .Select(held => (held.Piece, held.Courses.Highest))
            .OrderByDescending(top => top.Highest).Cast<(PieceId, int)?>().FirstOrDefault();
}
