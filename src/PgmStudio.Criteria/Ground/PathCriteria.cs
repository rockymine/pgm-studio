using PgmStudio.Vocabulary;
using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a laid path lies level across its line and is walked along it without a jump or a fall.</summary>
public static class PathCriteria
{
    /// <summary>The ground on either side of a path's line lies within <see cref="Tilt"/> blocks of each other.</summary>
    public static readonly Criterion PathLevelAcross = Criterion.Complaint("pathLevelAcross",
        "The ground on either side of a path's line lies within Tilt blocks of each other.", PieceKinds.Stroke, "heightDifference across", new Limit(nameof(Reach), Reach, "blocks"), new Limit(nameof(Tilt), Tilt, "blocks"));

    /// <summary>Each block of a path is at most one step up or down from the one before.</summary>
    public static readonly Criterion PathWalkedAlong = Criterion.Complaint("pathWalkedAlong",
        "Each block of a path is at most one step up or down from the one before.", PieceKinds.Stroke, "heightDifference along");

    /// <summary>A path lays at most <see cref="Overlaid"/> blocks over blocks a built thing laid.</summary>
    public static readonly Criterion PathOverNothingBuilt = Criterion.Complaint("pathOverNothingBuilt",
        "A path lays at most Overlaid blocks over blocks a built thing laid.", PieceKinds.Stroke, "extent laid over", new Limit(nameof(Overlaid), Overlaid, "blocks"));

    /// <summary>How far to each side of the line the ground is read.</summary>
    public const int Reach = 3;

    /// <summary>How many blocks of a built thing a path may lay over.</summary>
    public const int Overlaid = 0;

    /// <summary>The height difference across a path at which it tilts.</summary>
    public const int Tilt = 4;

    /// <summary>Every path criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [PathLevelAcross, PathWalkedAlong, PathOverNothingBuilt];

    /// <summary>Every path that fails a criterion, with the path blocks at its failing stations.</summary>
    public static IReadOnlyList<Judgement> Judge(WorldProvenance record, IEnumerable<StrokeRoute> routes)
    {
        var faults = new List<Judgement>();
        var laying = routes.Where(route => route.ClaimsGround).ToList();
        var over = Extent.LaidOver(record, laying.Select(route => route.Owner).ToHashSet(), piece => piece.Built);
        foreach (var route in laying)
        {
            var own = record.BlocksOf(route.Owner);
            var across = HeightDifference.Across(record, route.Line, Reach);
            var along = HeightDifference.Along(record, route.Owner, route.Line);
            Add(faults, PathLevelAcross, route, own, index => across[index] is { } tilt && Math.Abs(tilt) >= Tilt);
            Add(faults, PathWalkedAlong, route, own, index => along[index] is { } step && !Step.IsWalked(step));
            if (over.TryGetValue(route.Owner, out var built) && built.Count > Overlaid)
                faults.Add(PathOverNothingBuilt.Fails(route.Owner.ToString(), built));
        }
        return faults;
    }

    private static void Add(List<Judgement> faults, Criterion criterion, StrokeRoute route,
        IReadOnlyDictionary<(int X, int Z), CourseSet> own, Func<int, bool> fails)
    {
        var blocks = Enumerable.Range(0, route.Line.Count).Where(fails)
            .Select(index => route.Line[index])
            .Where(own.ContainsKey).Distinct()
            .Select(cell => (cell.X, own[cell].Highest, cell.Z)).ToList();
        if (blocks.Count > 0) faults.Add(criterion.Fails(route.Owner.ToString(), blocks));
    }
}
