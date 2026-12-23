using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The doors of a room and the floor a goal stands over, read off the build record.</summary>
public static class RoomFloor
{
    /// <summary>The widest floor read under a goal, in blocks along either axis.</summary>
    public const int Widest = 32;

    /// <summary>Each door column of a room: the place on its sill, and the column a player steps to.</summary>
    public static IReadOnlyList<(WalkPlace Door, Column Out)> Doors(WorldProvenance record, Subject room)
    {
        var doors = record.PlacesOf(room.Thing(), StampParts.HouseDoor);
        if (doors.Count == 0) return [];
        var ring = record.PlacesOf(room.Thing(), StampParts.HouseRing);
        var around = ColumnRect.Around(ring.Keys).Grown(1);
        var outside = Columns.Where(around, column => !ring.ContainsKey(column)).Reached([new Column(around.MinX, around.MinZ)]);
        return
        [
            .. doors.Select(door => new WalkPlace(door.Key.X, door.Key.Z, door.Value.Lowest))
                .SelectMany(place => ((Column)place.Cell).Beside().Where(outside.Contains).Select(near => (place, near))),
        ];
    }

    /// <summary>The blocks that fill the doorways of a room, which a player breaks or opens to enter.</summary>
    public static IReadOnlyList<LaidBlock> DoorFill(VoxelWorld world, WorldProvenance record, Subject room) =>
    [
        .. record.BlocksOf(room.Thing(), StampParts.HouseDoor)
            .SelectMany(column => column.Value.Courses(), (column, y) => (column.Key.X, Y: y, column.Key.Z, Block: world.GetBlock(column.Key.X, y, column.Key.Z)))
            .Where(held => DoorFills.Contains(held.Block.Id)).Select(held => new LaidBlock(held.X, held.Y, held.Z, held.Block.Id, held.Block.Data)),
    ];

    private static readonly IReadOnlySet<int> DoorFills =
        DoorMaterials.All.Where(choice => choice.Material != DoorMaterial.Air).Select(choice => Blocks.IdOf(choice.Block)).ToHashSet();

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

    private static (PieceId Owner, int Top)? Top(WorldProvenance record, Column cell) =>
        record.StackAt(cell.X, cell.Z)
            .Where(held => held.Piece.OfTheGround)
            .Select(held => (held.Piece, held.Courses.Highest))
            .OrderByDescending(top => top.Highest).Cast<(PieceId, int)?>().FirstOrDefault();
}
