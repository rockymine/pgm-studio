using PgmStudio.Domain;
using PgmStudio.Measures;
using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a wool room stands in a corner of the void and that the void starts at its walls.</summary>
public static class WoolRoomCriteria
{
    /// <summary>A wool room no enclosure roofs has at least two faces on the void.</summary>
    public static readonly Criterion WoolRoomInCorner = Criterion.Complaint("woolRoomInCorner",
        "A wool room no enclosure roofs has at least two faces on the void.", ThingKinds.WoolRoom, "extent void",
        new Limit(nameof(FacesOnVoidLeast), FacesOnVoidLeast, "faces"), new Limit(nameof(FacePercent), FacePercent, "percent")) with { Rule = LayoutRules.WoolRoomOnGround };

    /// <summary>No face of a wool room on the void has a strip players walk along before the void.</summary>
    public static readonly Criterion WoolRoomNotWalkedRound = Criterion.Complaint("woolRoomNotWalkedRound",
        "No face of a wool room on the void has a strip players walk along before the void.", ThingKinds.WoolRoom, null,
        new Limit(nameof(Reach), Reach, "blocks"));

    /// <summary>Every wool room door opens onto a place one step from its sill.</summary>
    public static readonly Criterion WoolDoorMeetsGround = Criterion.Complaint("woolDoorMeetsGround",
        "Every wool room door opens onto a place one step from its sill.", ThingKinds.WoolRoom, null) with { Rule = LayoutRules.WoolDoorGround };

    /// <summary>A wool room shares no face with a spawn's room.</summary>
    public static readonly Criterion WoolRoomApartFromSpawn = Criterion.Complaint("woolRoomApartFromSpawn",
        "A wool room shares no face with a spawn's room.", ThingKinds.WoolRoom, "distance beside") with { Rule = LayoutRules.WoolRoomTouchesSpawn };

    /// <summary>A redstone line lies within <see cref="MarkReach"/> columns of every wool room door, .</summary>
    public static readonly Criterion WoolDoorMarked = Criterion.Complaint("woolDoorMarked",
        "A redstone line lies within MarkReach columns of every wool room door.", ThingKinds.WoolRoom, null, new Limit(nameof(MarkReach), MarkReach, "columns"));

    /// <summary>How far out from a face the void starts for the face to be on it, in blocks.</summary>
    public const int Reach = 3;

    /// <summary>The fewest faces on the void a wool room may have.</summary>
    public const int FacesOnVoidLeast = 2;

    /// <summary>The least percent of a face's columns meeting the void for the face to be on it.</summary>
    public const int FacePercent = 50;

    /// <summary>Whether a face whose columns meet the void at this share is on the void.</summary>
    public static bool OnTheVoid(double share) => share * 100 >= FacePercent;

    /// <summary>The most columns between a door and its entrance redstone line.</summary>
    public const int MarkReach = 2;

    /// <summary>Every wool room criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All =
        [WoolRoomInCorner, WoolRoomNotWalkedRound, WoolDoorMeetsGround, WoolRoomApartFromSpawn, WoolDoorMarked];

    /// <summary>Every wool room at fault, with the blocks each criterion names.</summary>
    /// <param name="voidFrom">The course void is read from.</param>
    /// <param name="reached">The places reached from a spawn.</param>
    /// <param name="ground">The ground walked, wool room doors open.</param>
    public static IReadOnlyList<Judgement> Judge(VoxelWorld world, WorldProvenance record, int voidFrom, IReadOnlySet<WalkPlace> reached, WalkGround ground)
    {
        var faults = new List<Judgement>();
        var spawns = Subject.Columns(record, ThingKinds.Spawn);
        var marked = Subject.Columns(record, ThingKinds.RedstoneLine, StampParts.Line);
        var standing = reached.ToLookup(place => (place.X, place.Z));
        var rooms = Subject.Things(record, ThingKinds.WoolRoom);
        foreach (var room in rooms)
        {
            var blocks = record.BlocksOf(room);
            if (blocks.Count == 0) continue;
            var bounds = ColumnRect.Around(blocks.Keys);
            var floor = blocks.Values.Min(courses => courses.Lowest);
            if (blocks.Keys.Any(cell => record.StackAt(cell.X, cell.Z)
                    .Any(claim => claim.Owner?.Kind == ThingKinds.Enclosure && claim.Courses is { IsEmpty: false } held && held.Highest > floor)))
                continue;
            var faces = Extent.Faces(bounds, Reach, (x, z) => Extent.Void(world, record, x, z, voidFrom));
            if (faces.Count(face => OnTheVoid(face.Share)) < FacesOnVoidLeast)
                faults.Add(WoolRoomInCorner.Fails(room.ToString(),
                    [.. faces.Where(face => !OnTheVoid(face.Share)).SelectMany(face => Columns.Of(bounds.Strip(face.Side, -1)))
                             .Select(cell => (cell.X, floor, cell.Z))]));
            var round = faces.Where(face => OnTheVoid(face.Share))
                .SelectMany(face => Columns.Of(bounds.Strip(face.Side, Reach)))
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
            var touching = Distance.Beside(record, room, spawns).Select(cell => (cell.X, floor, cell.Z)).ToList();
            if (touching.Count > 0) faults.Add(WoolRoomApartFromSpawn.Fails(room.ToString(), touching));
        }
        return faults;
    }

    private static bool Near(IReadOnlySet<(int X, int Z)> marked, (int X, int Z) door) =>
        Columns.Of(new ColumnRect(door.X, door.Z, door.X + 1, door.Z + 1).Grown(MarkReach)).Any(column => marked.Contains(column));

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
}
