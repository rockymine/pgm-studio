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

    private static readonly string[] WallParts = [StampParts.Wall, StampParts.Door, StampParts.Window, StampParts.Gable];

    /// <summary>Each door of a room: the place under its wall, and the open column a player steps out to.</summary>
    public static IReadOnlyList<(WalkPlace Door, Column Out)> Doors(WorldProvenance record, WalkGround ground, Subject room)
    {
        var walls = Tops(IsWall);
        var standing = Tops(part => IsWall(part) || Named(part) == StampParts.PostAndBeam);
        var under = walls.Keys.Where(ground.Stacks.ContainsKey).SelectMany(cell => ground.Stacks[cell])
            .Where(place => walls[place.Cell] > place.Y + Walk.Headroom - 1 && Open(record, place.Cell, place.Y) && !OnSill(place)).ToList();
        if (under.Count == 0) return [];
        var frame = ColumnRect.Around(walls.Keys);
        var lowest = under.Min(place => place.Y);
        return
        [
            .. under.Where(place => Step.IsWalked(place.Y - lowest))
                .SelectMany(place => ((Column)place.Cell).Beside()
                    .Where(near => Open(record, near, place.Y) && Leaves(place, near))
                    .Select(near => (place, near))),
        ];

        Dictionary<(int X, int Z), int> Tops(Func<string?, bool> counts) => room.BlocksIn(record).Keys
            .Select(cell => (Cell: cell, Held: record.StackAt(cell.X, cell.Z).Where(held => held.Piece == room.Piece && counts(held.Part)).ToList()))
            .Where(column => column.Held.Count > 0).ToDictionary(column => column.Cell, column => column.Held.Max(held => held.Courses.Highest));

        bool OnSill(WalkPlace place) =>
            record.BlockAt(place.X, place.Y - 1, place.Z) is { Part: { } part } below && below.Piece == room.Piece && IsWall(part);

        bool Leaves(WalkPlace place, Column near)
        {
            var outward = new BlockEdge(place.Cell, near).Side;
            for (var cell = near; frame.Contains(cell); cell = cell.Toward(outward))
                if (standing.TryGetValue(cell, out var top) && top > place.Y) return false;
            return true;
        }
    }

    private static bool IsWall(string? part) => part is null || WallParts.Contains(Named(part));

    private static string? Named(string? part) => part?[(part.LastIndexOf('/') + 1)..];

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
