using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>How far the ground before a door is read.</summary>
/// <param name="Blocks">The blocks ahead of the door.</param>
/// <param name="Beside">The blocks past the room on each side.</param>
public readonly record struct DoorReach(int Blocks, int Beside);

/// <summary>The doors of a room in one line on one side, with the ground ahead of them.</summary>
/// <param name="Room">The room the doors belong to.</param>
/// <param name="Side">The side a player steps out over.</param>
/// <param name="Face">The rectangle round the whole room.</param>
/// <param name="Sill">The rectangle round the door columns.</param>
/// <param name="Doors">The place on the sill of each door column.</param>
public sealed record DoorFront(PieceId Room, Side Side, ColumnRect Face, ColumnRect Sill, IReadOnlyList<WalkPlace> Doors)
{
    /// <summary>The lane before the doors, as wide as the face of the room and widened by the blocks beside.</summary>
    public ColumnRect Lane(DoorReach reach)
    {
        var lane = Face.Strip(Side, reach.Blocks);
        return Sides.All.Where(side => side.AlongX() != Side.AlongX()).Aggregate(lane, (all, side) => all.Around(lane.Strip(side, reach.Beside)));
    }

    /// <summary>The <see cref="Lane"/> with the line of the doors a walk starts on.</summary>
    public ColumnRect Ahead(DoorReach reach) => Sill.Around(Lane(reach));
}

/// <summary>The doors of a room and the floor a goal stands over, read off the build record.</summary>
public static class RoomFloor
{
    /// <summary>The widest floor read under a goal, in blocks along either axis.</summary>
    public const int Widest = 32;

    /// <summary>How many blocks ahead of a door a wall across the way is looked for.</summary>
    public const int AheadReach = 10;

    /// <summary>The strip before a door that holds <paramref name="column"/>, with its reach, in words, or null for none.</summary>
    /// <param name="record">The record the doors are read from.</param>
    /// <param name="approaches">The columns of every strip.</param>
    /// <param name="column">The column asked.</param>
    public static string? ApproachAt(WorldProvenance record, Columns approaches, Column column)
    {
        var strips = Fronts(record).Select(front =>
        {
            var end = column;
            while (approaches.Contains(end)) end = end.Toward(front.Side, 1);
            return (Front: front, Reach: -front.Face.InFrom(front.Side, end) - 1);
        });
        return strips.Where(strip => strip.Front.Lane(new DoorReach(Math.Max(0, strip.Reach), 0)).Contains(column)).OrderBy(strip => strip.Reach).FirstOrDefault()
            is { Front: { } front, Reach: var reach } ? $"the strip before the {front.Side.Word()} door of {front.Room} reaches {reach} blocks out" : null;
    }

    /// <summary>How far to each side of a room a way round a wall is followed.</summary>
    public const int BesideReach = 20;

    /// <summary>Each door column of a room: the place on its sill, and the column a player steps to.</summary>
    public static IReadOnlyList<(WalkPlace Door, Column Out)> Doors(WorldProvenance record, Subject room)
    {
        var doors = record.PlacesOf(room.OnePiece(), StampParts.HouseDoor);
        if (doors.Count == 0) return [];
        var ring = record.PlacesOf(room.OnePiece(), StampParts.HouseRing);
        var around = ColumnRect.Around(ring.Keys).Grown(1);
        var outside = Columns.Where(around, column => !ring.ContainsKey(column)).Reached([new Column(around.MinX, around.MinZ)]);
        return
        [
            .. doors.Select(door => new WalkPlace(door.Key.X, door.Key.Z, door.Value.Lowest))
                .SelectMany(place => ((Column)place.Cell).Beside().Where(outside.Contains).Select(near => (place, near))),
        ];
    }

    /// <summary>The doors of every wool room and spawn, those of a room in one line on one side together.</summary>
    public static IReadOnlyList<DoorFront> Fronts(WorldProvenance record) =>
    [
        .. from room in Subject.Rooms(record)
           from door in Doors(record, room)
           let side = new BlockEdge(door.Door.Cell, door.Out).Side
           group door.Door by (Room: room, Side: side, Line: side.Outward().X != 0 ? door.Door.X : door.Door.Z) into front
           select new DoorFront(front.Key.Room, front.Key.Side, ColumnRect.Around(record.PlacesOf(front.Key.Room, StampParts.HouseRing).Keys),
               ColumnRect.Around(front.Select(door => door.Cell)), [.. front]),
    ];

    /// <summary>The blocks that fill the doorways of a room, which a player breaks or opens to enter.</summary>
    public static IReadOnlyList<BlockRead> DoorFill(IBlockSource world, WorldProvenance record, Subject room) =>
    [
        .. record.BlocksOf(room.OnePiece(), StampParts.HouseDoor)
            .SelectMany(column => column.Value.Courses(), (column, y) => BlockRead.Of(world, column.Key.X, y, column.Key.Z))
            .Where(block => DoorFills.Contains(block.Id)),
    ];

    private static readonly IReadOnlySet<int> DoorFills =
        DoorMaterials.All.Where(choice => choice.Material != DoorMaterial.Air).Select(choice => Blocks.IdOf(choice.Block)).ToHashSet();

    /// <summary>The rectangle of level ground of one piece round a column, or null where it is no rectangle.</summary>
    public static ColumnRect? Under(WorldProvenance record, Column from)
    {
        if (HeightDifference.Ground(record, from.X, from.Z) is not { } start) return null;
        var frame = ColumnRect.FromSize(from.X, from.Z, 1, 1).Grown(Widest);
        var floor = Columns.Where(frame, column => HeightDifference.Ground(record, column.X, column.Z) == start).Reached([from]);
        var bounds = floor.Bounds;
        if (frame.Grown(-1).Intersect(bounds) != bounds) return null;
        return floor.Count == bounds.Area ? bounds : null;
    }
}
