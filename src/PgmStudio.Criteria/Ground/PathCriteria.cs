using PgmStudio.Vocabulary;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a laid path lies level across its line and is walked along it without a jump or a fall.</summary>
public static class PathCriteria
{
    /// <summary>The ground on either side of a path's line lies within <see cref="Tilt"/> blocks of each other.</summary>
    public static readonly Criterion PathLevelAcross = Criterion.Complaint("pathLevelAcross", CriteriaGroups.Ground,
        "The ground on either side of a path's line lies within Tilt blocks of each other.", Subject.Each(PieceKinds.Stroke), "heightDifference across", Limit.Most(nameof(Reach), Reach, "blocks"), Limit.Most(nameof(Tilt), Tilt - 1, "blocks"));

    /// <summary>Each block of a path is at most one step up or down from the one before.</summary>
    public static readonly Criterion PathWalkedAlong = Criterion.Complaint("pathWalkedAlong", CriteriaGroups.Ground,
        "Each block of a path is at most one step up or down from the one before.", Subject.Each(PieceKinds.Stroke), "heightDifference along");

    /// <summary>A path lays at most <see cref="Overlaid"/> blocks over blocks a built thing laid.</summary>
    public static readonly Criterion PathOverNothingBuilt = Criterion.Complaint("pathOverNothingBuilt", CriteriaGroups.Ground,
        "A path lays at most Overlaid blocks over blocks a built thing laid.", Subject.Each(PieceKinds.Stroke), "extent laid over", Limit.Most(nameof(Overlaid), Overlaid, "blocks"));

    /// <summary>How far to each side of the line the ground is read.</summary>
    public const int Reach = 3;

    /// <summary>How many blocks of a built thing a path may lay over.</summary>
    public const int Overlaid = 0;

    /// <summary>The height difference across a path at which it tilts.</summary>
    public const int Tilt = 4;

    /// <summary>Every path criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [PathLevelAcross, PathWalkedAlong, PathOverNothingBuilt];

    /// <summary>Every path that fails a criterion, with the path blocks at its failing stations.</summary>
    internal static IReadOnlyList<Judgement> Judge(Space space)
    {
        var record = space.Record;
        var faults = new List<Judgement>();
        var laying = record.PiecesLaying(StampParts.Paving).Select(path => (path.Id, Line: path.Shape!.Centreline())).ToList();
        var over = Extent.LaidOver(record, laying.Select(path => path.Id).ToHashSet(), piece => piece.Built);
        foreach (var (path, line) in laying)
        {
            var own = record.BlocksOf(path);
            var across = HeightDifference.Across(record, line, Reach);
            var along = HeightDifference.Along(record, path, line);
            Add(faults, PathLevelAcross, path, line, own, index => across[index] is { } tilt && Math.Abs(tilt) >= Tilt);
            Add(faults, PathWalkedAlong, path, line, own, index => along[index] is { } step && !Step.IsWalked(step));
            if (over.TryGetValue(path, out var built) && built.Count > Overlaid)
                faults.Add(PathOverNothingBuilt.Fails(path, built));
        }
        return faults;
    }

    private static void Add(List<Judgement> faults, Criterion criterion, PieceId path, IReadOnlyList<(int X, int Z)> line,
        IReadOnlyDictionary<(int X, int Z), CourseSet> own, Func<int, bool> fails)
    {
        var blocks = Enumerable.Range(0, line.Count).Where(fails)
            .Select(index => line[index])
            .Where(own.ContainsKey).Distinct()
            .Select(cell => (cell.X, own[cell].Highest, cell.Z)).ToList();
        if (blocks.Count > 0) faults.Add(criterion.Fails(path, blocks));
    }
}
