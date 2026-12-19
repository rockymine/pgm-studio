using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a goal sits centred on the floor under it and a room's pad on each of its doors.</summary>
public static class AlignmentCriteria
{
    /// <summary>A goal over a rectangular floor shares the floor's odd or even width along both axes.</summary>
    public const string GoalCentres = "goalCentres";

    /// <summary>A goal over a rectangular floor sits at the floor's middle along both axes.</summary>
    public const string GoalCentred = "goalCentred";

    /// <summary>A spawn or wool room's pad shares the odd or even width of each door it has, along that door.</summary>
    public const string PadCentresOnDoor = "padCentresOnDoor";

    /// <summary>The narrowest opening judged as a door, in blocks.</summary>
    public const int NarrowestDoor = 2;

    /// <summary>The widest floor a goal is judged on, in blocks along either axis.</summary>
    public const int WidestFloor = 32;

    /// <summary>Every alignment criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<string> All = [GoalCentres, GoalCentred, PadCentresOnDoor];

    /// <summary>Every goal and room pad at fault, with its blocks and what it was measured against.</summary>
    /// <param name="ground">The ground walked, wool room doors open.</param>
    public static IReadOnlyList<PieceJudgement> Judge(WorldProvenance record, MapIntent intent, WalkGround ground)
    {
        var expanded = SymmetryExpander.Expand(intent);
        var faults = new List<PieceJudgement>();
        foreach (var (stamp, part) in (expanded.Destroyables ?? []).Select(goal => (goal.Stamp, ObjectiveStamper.BodyPart))
                     .Concat((expanded.Cores ?? []).Select(goal => (goal.Stamp, ObjectiveStamper.CasingPart))))
        {
            if (Extent.Box(record, new Subject(stamp, part)) is not { } box) continue;
            var centre = ((box.MinX + box.LastX) / 2, (box.MinZ + box.LastZ) / 2);
            if (Floor(record, centre) is not { } floor) continue;
            var (alongX, alongZ) = (box.MinX + box.LastX - floor.MinX - floor.MaxX, box.MinZ + box.LastZ - floor.MinZ - floor.MaxZ);
            var says = $"{box.Width} by {box.Depth} over a floor {floor.MaxX - floor.MinX + 1} by {floor.MaxZ - floor.MinZ + 1} "
                       + $"at {floor.MinX},{floor.MinZ}..{floor.MaxX},{floor.MaxZ}, off its middle by {alongX / 2.0:0.#} along x and {alongZ / 2.0:0.#} along z";
            if (alongX % 2 != 0 || alongZ % 2 != 0)
                faults.Add(new PieceJudgement(GoalCentres, stamp.ToString(), null, [.. box.Blocks()], says));
            else if (alongX != 0 || alongZ != 0)
                faults.Add(new PieceJudgement(GoalCentred, stamp.ToString(), null, [.. box.Blocks()], says));
        }
        faults.AddRange(Pads(record, ground));
        return faults;
    }

    private static IEnumerable<PieceJudgement> Pads(WorldProvenance record, WalkGround ground)
    {
        var rooms = record.Every.Select(entry => entry.Claim.Owner).OfType<StampId>()
            .Where(owner => owner.Kind is ThingKinds.Spawn or ThingKinds.WoolRoom).Distinct().OrderBy(owner => owner.ToString());
        foreach (var room in rooms)
        {
            var pad = record.PartOf(room, PadStamp.PadPart);
            var blocks = record.BlocksOf(room);
            if (pad.Count == 0 || blocks.Count == 0) continue;
            var (padMinX, padMaxX) = (pad.Keys.Min(cell => cell.X), pad.Keys.Max(cell => cell.X));
            var (padMinZ, padMaxZ) = (pad.Keys.Min(cell => cell.Z), pad.Keys.Max(cell => cell.Z));
            var sides = WoolRoomCriteria.Doors(record, ground, room, blocks)
                .GroupBy(entry => (X: entry.Out.X - entry.Door.X, Z: entry.Out.Z - entry.Door.Z), entry => entry.Door);
            foreach (var side in sides)
            {
                var alongX = side.Key.X == 0;
                foreach (var door in Runs(side.Distinct().OrderBy(place => alongX ? place.Z : place.X).ThenBy(place => alongX ? place.X : place.Z), alongX).Where(door => door.Count >= NarrowestDoor))
                {
                    var (doorLow, doorHigh) = alongX ? (door[0].X, door[^1].X) : (door[0].Z, door[^1].Z);
                    var (padLow, padHigh) = alongX ? (padMinX, padMaxX) : (padMinZ, padMaxZ);
                    if ((doorHigh - doorLow - padHigh + padLow) % 2 == 0) continue;
                    yield return new PieceJudgement(PadCentresOnDoor, room.ToString(), null,
                        [.. door.Select(place => (place.X, place.Y, place.Z))],
                        $"a door {doorHigh - doorLow + 1} wide and a pad {padHigh - padLow + 1} wide along {(alongX ? "x" : "z")}, the pad at {padMinX},{padMinZ}..{padMaxX},{padMaxZ}");
                }
            }
        }
    }

    private static IEnumerable<List<WalkPlace>> Runs(IEnumerable<WalkPlace> doors, bool alongX)
    {
        var run = new List<WalkPlace>();
        foreach (var place in doors)
        {
            if (run.Count > 0 && (alongX ? place.Z != run[^1].Z || place.X != run[^1].X + 1 : place.X != run[^1].X || place.Z != run[^1].Z + 1))
            {
                yield return run;
                run = [];
            }
            run.Add(place);
        }
        if (run.Count > 0) yield return run;
    }

    private static (int MinX, int MinZ, int MaxX, int MaxZ)? Floor(WorldProvenance record, (int X, int Z) from)
    {
        if (Top(record, from) is not { } start) return null;
        var floor = new HashSet<(int X, int Z)> { from };
        var open = new Queue<(int X, int Z)>([from]);
        while (open.TryDequeue(out var cell))
            foreach (var (stepX, stepZ) in Sides)
            {
                var next = (cell.X + stepX, cell.Z + stepZ);
                if (Math.Abs(next.Item1 - from.X) > WidestFloor || Math.Abs(next.Item2 - from.Z) > WidestFloor) return null;
                if (!floor.Contains(next) && Top(record, next) == start && floor.Add(next)) open.Enqueue(next);
            }
        var (minX, minZ, maxX, maxZ) = (floor.Min(cell => cell.X), floor.Min(cell => cell.Z), floor.Max(cell => cell.X), floor.Max(cell => cell.Z));
        return floor.Count == (maxX - minX + 1) * (maxZ - minZ + 1) ? (minX, minZ, maxX, maxZ) : null;
    }

    private static (StampId Owner, int Top)? Top(WorldProvenance record, (int X, int Z) cell) =>
        record.StackAt(cell.X, cell.Z)
            .Where(claim => claim is { OfTheGround: true, Owner: not null, Courses.IsEmpty: false })
            .Select(claim => (claim.Owner!.Value, claim.Courses!.Value.Highest))
            .OrderByDescending(top => top.Highest).Cast<(StampId, int)?>().FirstOrDefault();

    private static readonly (int X, int Z)[] Sides = [(1, 0), (-1, 0), (0, 1), (0, -1)];
}
