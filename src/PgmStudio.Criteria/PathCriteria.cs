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
    public const string PathLevelAcross = "pathLevelAcross";

    /// <summary>Each block of a path is at most one step up or down from the one before.</summary>
    public const string PathWalkedAlong = "pathWalkedAlong";

    /// <summary>No more than <see cref="Doorway"/> stations of a path lie in the columns a spawn owns.</summary>
    public const string PathOutsideSpawn = "pathOutsideSpawn";

    /// <summary>How far to each side of the line the ground is read.</summary>
    public const int Reach = 3;

    /// <summary>How many stations a path may run into a spawn through its door.</summary>
    public const int Doorway = 3;

    /// <summary>The height difference across a path at which it tilts.</summary>
    public const int Tilt = 4;

    /// <summary>Every path criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<string> All = [PathLevelAcross, PathWalkedAlong, PathOutsideSpawn];

    /// <summary>Every path that fails a criterion, with the path blocks at its failing stations.</summary>
    public static IReadOnlyList<PieceJudgement> Judge(WorldProvenance record, IEnumerable<StrokeRoute> routes)
    {
        var faults = new List<PieceJudgement>();
        var spawns = record.Every.Where(entry => entry.Claim.Owner?.Kind == PgmStudio.Vocabulary.ThingKinds.Spawn)
            .Select(entry => entry.Cell).ToHashSet();
        foreach (var route in routes.Where(route => route.ClaimsGround))
        {
            var own = record.BlocksOf(route.Owner);
            var across = HeightDifference.Across(record, route.Line, Reach);
            var along = HeightDifference.Along(record, route.Owner, route.Line);
            Add(faults, PathLevelAcross, route, own, index => across[index] is { } tilt && Math.Abs(tilt) >= Tilt);
            Add(faults, PathWalkedAlong, route, own, index => along[index] is { } step && !Step.IsWalked(step));
            var inSpawn = route.Line.Where(spawns.Contains).Distinct()
                .Select(cell => (cell.X, own.TryGetValue(cell, out var laid) ? laid.Highest : (HeightDifference.GroundAt(record, cell.X, cell.Z) ?? 1) - 1, cell.Z)).ToList();
            if (inSpawn.Count > Doorway) faults.Add(new PieceJudgement(PathOutsideSpawn, route.Owner.ToString(), null, inSpawn));
        }
        return faults;
    }

    private static void Add(List<PieceJudgement> faults, string criterion, StrokeRoute route,
        IReadOnlyDictionary<(int X, int Z), CourseSet> own, Func<int, bool> fails)
    {
        var blocks = Enumerable.Range(0, route.Line.Count).Where(fails)
            .Select(index => route.Line[index])
            .Where(own.ContainsKey).Distinct()
            .Select(cell => (cell.X, own[cell].Highest, cell.Z)).ToList();
        if (blocks.Count > 0) faults.Add(new PieceJudgement(criterion, route.Owner.ToString(), null, blocks));
    }
}
