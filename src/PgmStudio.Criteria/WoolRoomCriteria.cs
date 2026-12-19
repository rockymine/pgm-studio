using PgmStudio.Measures;
using PgmStudio.Analysis.Playability;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a wool room stands in a corner of the void and that the void starts at its walls.</summary>
public static class WoolRoomCriteria
{
    /// <summary>A wool room no enclosure roofs has at least two faces on the void, as <c>WL23</c> reads them.</summary>
    public static readonly Criterion WoolRoomInCorner = Criterion.Complaint("woolRoomInCorner",
        "A wool room no enclosure roofs has at least two faces on the void, as WL23 reads them.", ThingKinds.WoolRoom, null,
        new Limit(nameof(WoolRooms.FacesOnVoidLeast), WoolRooms.FacesOnVoidLeast, "faces"));

    /// <summary>No face of a wool room on the void has a strip players walk along before the void.</summary>
    public static readonly Criterion WoolRoomNotWalkedRound = Criterion.Complaint("woolRoomNotWalkedRound",
        "No face of a wool room on the void has a strip players walk along before the void.", ThingKinds.WoolRoom, null,
        new Limit(nameof(WoolRooms.Reach), WoolRooms.Reach, "blocks"));

    /// <summary>Every wool room door opens onto a place one step from its sill, as <c>WL11</c> and <c>WL21</c> ask.</summary>
    public static readonly Criterion WoolDoorMeetsGround = Criterion.Complaint("woolDoorMeetsGround",
        "Every wool room door opens onto a place one step from its sill, as WL11 and WL21 ask.", ThingKinds.WoolRoom, null);

    /// <summary>A wool room shares no face with a spawn's room, as <c>WL14</c> asks.</summary>
    public static readonly Criterion WoolRoomApartFromSpawn = Criterion.Complaint("woolRoomApartFromSpawn",
        "A wool room shares no face with a spawn's room, as WL14 asks.", ThingKinds.WoolRoom, null);

    /// <summary>A redstone line lies within <see cref="MarkReach"/> columns of every wool room door, as <c>ST1</c> asks.</summary>
    public static readonly Criterion WoolDoorMarked = Criterion.Complaint("woolDoorMarked",
        "A redstone line lies within MarkReach columns of every wool room door, as ST1 asks.", ThingKinds.WoolRoom, null, new Limit(nameof(MarkReach), MarkReach, "columns"));

    /// <summary>The most columns between a door and its entrance redstone line.</summary>
    public const int MarkReach = 2;

    /// <summary>Every wool room criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All =
        [WoolRoomInCorner, WoolRoomNotWalkedRound, WoolDoorMeetsGround, WoolRoomApartFromSpawn, WoolDoorMarked];

    /// <summary>Every wool room at fault, with the blocks each criterion names.</summary>
    /// <param name="reached">The places reached from a spawn.</param>
    /// <param name="ground">The ground walked, wool room doors open.</param>
    public static IReadOnlyList<Judgement> Judge(WorldProvenance record, IReadOnlySet<WalkPlace> reached, WalkGround ground)
    {
        var faults = new List<Judgement>();
        var spawns = Subject.Columns(record, ThingKinds.Spawn);
        var marked = Subject.Columns(record, ThingKinds.RedstoneLine, StructureStamper.LinePart);
        var standing = reached.ToLookup(place => (place.X, place.Z));
        var rooms = Subject.Things(record, ThingKinds.WoolRoom);
        foreach (var room in rooms)
        {
            var blocks = record.BlocksOf(room);
            if (blocks.Count == 0) continue;
            var (minX, maxX) = (blocks.Keys.Min(cell => cell.X), blocks.Keys.Max(cell => cell.X));
            var (minZ, maxZ) = (blocks.Keys.Min(cell => cell.Z), blocks.Keys.Max(cell => cell.Z));
            var floor = blocks.Values.Min(courses => courses.Lowest);
            if (blocks.Keys.Any(cell => record.StackAt(cell.X, cell.Z)
                    .Any(claim => claim.Owner?.Kind == ThingKinds.Enclosure && claim.Courses is { IsEmpty: false } held && held.Highest > floor)))
                continue;
            var faces = WoolRooms.Faces(minX, minZ, maxX, maxZ, (x, z) => IsVoid(record, x, z));
            if (faces.Count(face => face.OnVoid) < WoolRooms.FacesOnVoidLeast)
                faults.Add(WoolRoomInCorner.Fails(room.ToString(),
                    [.. faces.Where(face => !face.OnVoid).SelectMany(face => Wall(face.Side, minX, minZ, maxX, maxZ))
                             .Select(cell => (cell.X, floor, cell.Z))]));
            var round = faces.Where(face => face.OnVoid)
                .SelectMany(face => Wall(face.Side, minX, minZ, maxX, maxZ)
                    .SelectMany(cell => Enumerable.Range(1, WoolRooms.Reach).Select(blocks => Out(face.Side, cell, blocks))))
                .SelectMany(cell => standing[cell]).Distinct()
                .Select(place => (place.X, place.Y - 1, place.Z)).ToList();
            if (round.Count > 0) faults.Add(WoolRoomNotWalkedRound.Fails(room.ToString(), round));
            var doors = Doors(record, ground, room, blocks).ToList();
            var unmarked = doors.Select(entry => entry.Door).Distinct()
                .Where(door => !Near(marked, (door.X, door.Z))).Select(door => (door.X, door.Y - 1, door.Z)).ToList();
            if (unmarked.Count > 0) faults.Add(WoolDoorMarked.Fails(room.ToString(), unmarked));
            var sills = doors
                .GroupBy(entry => entry.Door)
                .Where(group => !group.Any(entry => ground.Stacks.TryGetValue(entry.Out, out var stack)
                    && stack.Any(place => Step.IsWalked(place.Y - entry.Door.Y))))
                .Select(group => (group.Key.X, group.Key.Y - 1, group.Key.Z)).ToList();
            if (sills.Count > 0) faults.Add(WoolDoorMeetsGround.Fails(room.ToString(), sills));
            var touching = blocks.Keys.Where(cell => Geom.Cells.N4(cell).Any(spawns.Contains))
                .Select(cell => (cell.X, floor, cell.Z)).ToList();
            if (touching.Count > 0) faults.Add(WoolRoomApartFromSpawn.Fails(room.ToString(), touching));
        }
        return faults;
    }

    private static bool Near(IReadOnlySet<(int X, int Z)> marked, (int X, int Z) door)
    {
        for (var acrossX = -MarkReach; acrossX <= MarkReach; acrossX++)
            for (var acrossZ = -MarkReach; acrossZ <= MarkReach; acrossZ++)
                if (marked.Contains((door.X + acrossX, door.Z + acrossZ))) return true;
        return false;
    }

    private static IEnumerable<(WalkPlace Door, (int X, int Z) Out)> Doors(WorldProvenance record, WalkGround ground, StampId room,
        IReadOnlyDictionary<(int X, int Z), CourseSet> blocks)
    {
        var floors = blocks.Keys.Where(ground.Stacks.ContainsKey).SelectMany(cell => ground.Stacks[cell])
            .Where(place => record.ClaimAt(place.X, place.Y - 1, place.Z)?.Owner == room).ToList();
        if (floors.Count == 0) return [];
        var lowest = floors.Min(place => place.Y);
        var onFloor = floors.Where(place => Step.IsWalked(place.Y - lowest)).ToLookup(place => (place.X, place.Z));
        return onFloor.SelectMany(group => group)
            .Where(place => blocks[(place.X, place.Z)].Highest > place.Y + Walk.Headroom)
            .SelectMany(place => Geom.Cells.N4((place.X, place.Z)).Select(cell => (X: cell.Item1, Z: cell.Item2))
                .Where(cell => !onFloor.Contains(cell) && Open(record, cell, place.Y))
                .Select(cell => (place, cell)));
    }

    private static bool Open(WorldProvenance record, (int X, int Z) cell, int y) =>
        Enumerable.Range(y, Walk.Headroom).All(height => record.ClaimAt(cell.X, height, cell.Z) is null);

    private static bool IsVoid(WorldProvenance record, int x, int z) =>
        record.StackAt(x, z).All(claim => claim.Courses is not { IsEmpty: false } held || held.Highest < 2);

    private static IEnumerable<(int X, int Z)> Wall(string side, int minX, int minZ, int maxX, int maxZ) => side switch
    {
        "north" => Enumerable.Range(minX, maxX - minX + 1).Select(x => (x, minZ)),
        "south" => Enumerable.Range(minX, maxX - minX + 1).Select(x => (x, maxZ)),
        "east" => Enumerable.Range(minZ, maxZ - minZ + 1).Select(z => (maxX, z)),
        _ => Enumerable.Range(minZ, maxZ - minZ + 1).Select(z => (minX, z)),
    };

    private static (int X, int Z) Out(string side, (int X, int Z) cell, int blocks) => side switch
    {
        "north" => (cell.X, cell.Z - blocks),
        "south" => (cell.X, cell.Z + blocks),
        "east" => (cell.X + blocks, cell.Z),
        _ => (cell.X - blocks, cell.Z),
    };
}
