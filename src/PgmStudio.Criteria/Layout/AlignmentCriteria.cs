using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Intent;
using PgmStudio.World;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a monument or core sits centred on the rectangular floor it stands over.</summary>
public static class AlignmentCriteria
{
    /// <summary>The widest floor a goal is judged on, in blocks along either axis.</summary>
    public const int WidestFloor = 32;

    /// <summary>A goal over a rectangular floor shares the floor's odd or even width along both axes.</summary>
    public static readonly Criterion GoalCentres = Criterion.Complaint("goalCentres", CriteriaGroups.Layout,
        "A goal over a rectangular floor shares the floor's odd or even width along both axes.", Subject.Region(PlayRegions.Goal), "extent box",
        Limit.Most(nameof(WidestFloor), WidestFloor, "blocks"));

    /// <summary>A goal over a rectangular floor sits at the floor's middle along both axes.</summary>
    public static readonly Criterion GoalCentred = Criterion.Complaint("goalCentred", CriteriaGroups.Layout,
        "A goal over a rectangular floor sits at the floor's middle along both axes.", Subject.Region(PlayRegions.Goal), "extent box",
        Limit.Most(nameof(WidestFloor), WidestFloor, "blocks"));

    /// <summary>Every alignment criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [GoalCentres, GoalCentred];

    /// <summary>Every goal at fault, with its blocks and the floor it stands over.</summary>
    internal static IReadOnlyList<Judgement> Judge(Space space)
    {
        var (record, expanded) = (space.Record, space.Stated);
        var faults = new List<Judgement>();
        foreach (var (stamp, part) in (expanded.Destroyables ?? []).Select(goal => (goal.Stamp, StampParts.Body))
                     .Concat((expanded.Cores ?? []).Select(goal => (goal.Stamp, StampParts.Casing))))
        {
            if (Extent.Box(record, new Subject(stamp, part)) is not { } box) continue;
            var goal = box.Footprint;
            if (Floor(record, Column.Holding(goal.CenterX, goal.CenterZ)) is not { } floor) continue;
            var (alongX, alongZ) = (Alignment.Of(floor.X, goal.X).OffCentre, Alignment.Of(floor.Z, goal.Z).OffCentre);
            var says = $"{box.Width} by {box.Depth} over a floor {floor.Width} by {floor.Depth} "
                       + $"at {floor.MinX},{floor.MinZ}..{floor.LastX},{floor.LastZ}, off its middle by {alongX / 2.0:0.#} along x and {alongZ / 2.0:0.#} along z";
            if (alongX % 2 != 0 || alongZ % 2 != 0)
                faults.Add(GoalCentres.Fails(stamp, [.. box.Blocks()], says));
            else if (alongX != 0 || alongZ != 0)
                faults.Add(GoalCentred.Fails(stamp, [.. box.Blocks()], says));
        }
        return faults;
    }

    private static ColumnRect? Floor(WorldProvenance record, Column from)
    {
        if (Top(record, from) is not { } start) return null;
        var frame = new ColumnRect(from.X, from.Z, from.X + 1, from.Z + 1).Grown(WidestFloor);
        var floor = Columns.Where(frame, column => Top(record, column) == start).Reached([from]);
        var bounds = floor.Bounds;
        if (frame.Grown(-1).Intersect(bounds) != bounds) return null;
        return floor.Count == bounds.Width * bounds.Depth ? bounds : null;
    }

    private static (PieceId Owner, int Top)? Top(WorldProvenance record, (int X, int Z) cell) =>
        record.StackAt(cell.X, cell.Z)
            .Where(held => held.Piece.OfTheGround)
            .Select(held => (held.Piece, held.Courses.Highest))
            .OrderByDescending(top => top.Highest).Cast<(PieceId, int)?>().FirstOrDefault();
}
