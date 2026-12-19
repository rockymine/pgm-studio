using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Pgm.Authoring;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a monument or core sits centred on the rectangular floor it stands over.</summary>
public static class AlignmentCriteria
{
    /// <summary>The widest floor a goal is judged on, in blocks along either axis.</summary>
    public const int WidestFloor = 32;

    /// <summary>A goal over a rectangular floor shares the floor's odd or even width along both axes.</summary>
    public static readonly Criterion GoalCentres = Criterion.Complaint("goalCentres",
        "A goal over a rectangular floor shares the floor's odd or even width along both axes.", null, "extent box",
        new Limit(nameof(WidestFloor), WidestFloor, "blocks"));

    /// <summary>A goal over a rectangular floor sits at the floor's middle along both axes.</summary>
    public static readonly Criterion GoalCentred = Criterion.Complaint("goalCentred",
        "A goal over a rectangular floor sits at the floor's middle along both axes.", null, "extent box",
        new Limit(nameof(WidestFloor), WidestFloor, "blocks"));

    /// <summary>Every alignment criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [GoalCentres, GoalCentred];

    /// <summary>Every goal at fault, with its blocks and the floor it stands over.</summary>
    public static IReadOnlyList<Judgement> Judge(WorldProvenance record, MapIntent intent)
    {
        var expanded = SymmetryExpander.Expand(intent);
        var faults = new List<Judgement>();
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
                faults.Add(GoalCentres.Fails(stamp.ToString(), [.. box.Blocks()], says));
            else if (alongX != 0 || alongZ != 0)
                faults.Add(GoalCentred.Fails(stamp.ToString(), [.. box.Blocks()], says));
        }
        return faults;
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
