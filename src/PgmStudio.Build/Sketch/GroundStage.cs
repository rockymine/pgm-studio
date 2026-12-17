using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Sketch;

/// <summary>The rules of a sketch ground's making, asked of every stage of its history at the <c>Ground</c>
/// station. Served by <c>GET /api/rules</c> from the docstrings here, the way every gate family's are.</summary>
public static class GroundRules
{
    /// <summary>A stage of the ground cuts ground it may not cut: a mesh any ground, a lofted side the ground of
    /// another standing shape, a modifier the ground of a held shape.</summary>
    /// <remarks>Either move the shape in <c>shapes</c> or the modifier in <c>modifiers</c> until it cuts no ground
    /// of the stage the finding names, or delete the modifier from <c>modifiers</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Board, RuleConcern.Terrain)]
    public const string CutsUnread = "GS1";

    /// <summary>The studio failed to record a stage of the ground: the top course of a column is not where the
    /// record of the stages leaves it.</summary>
    /// <remarks>Report the error with the column the finding names.</remarks>
    [Rule(RuleCategory.Internal, RuleConcern.Terrain, RuleConcern.Studio)]
    public const string RecordDisagrees = "GS2";

    /// <summary>A stage of the ground moves a column that has no drawn shape of the layout under it.</summary>
    /// <remarks>Add a shape to <c>shapes</c> that covers the column the finding names.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Board, RuleConcern.Terrain)]
    public const string OffTheLand = "GS3";
}

/// <summary>One step of a sketch ground's history as the <see cref="CheckStation.Ground"/> station reads it, with what it cut and the land.</summary>
public sealed record GroundStage(BuildStep Step)
{
    private static readonly IReadOnlyDictionary<(int X, int Z), IReadOnlyList<BuildStep>> NoCut =
        new Dictionary<(int X, int Z), IReadOnlyList<BuildStep>>();

    /// <summary>Per column this step cut, the steps whose courses it took away.</summary>
    public IReadOnlyDictionary<(int X, int Z), IReadOnlyList<BuildStep>> Cut { get; init; } = NoCut;

    /// <summary>The columns the first step laid.</summary>
    public IReadOnlySet<(int X, int Z)> Land { get; init; } = new HashSet<(int X, int Z)>();

    /// <summary>On the last step only, per replayed column the courses the history leaves.</summary>
    public IReadOnlyDictionary<(int X, int Z), CourseSet>? Record { get; init; }

    /// <summary>On the last step only, the solid runs the ground was built as.</summary>
    public IReadOnlyList<ColumnSegment>? Columns { get; init; }

    /// <summary>Whether this step may cut ground <paramref name="laidBy"/> laid at <paramref name="cell"/>. A
    /// mesh cuts none. Any other step cuts its own ground and the drawn shapes'; a standing shape's outline
    /// cuts whatever it is stated over and its lofted sides no other standing shape's ground; a modifier cuts
    /// every ground nothing holds, a fix the ground its reach moves and the lofted sides of a held shape, and the
    /// rooms and an enclosure whatever they stand on.</summary>
    public bool Reads(BuildStep laidBy, (int X, int Z) cell) => Step.Kind switch
    {
        BuildStepKinds.Mesh => false,
        _ when ReferenceEquals(laidBy, Step) || laidBy.Kind == BuildStepKinds.Shapes => true,
        var kind when BuildStepKinds.Standing.Contains(kind) => !Step.Sides.Contains(cell),
        BuildStepKinds.Modifier => laidBy.Hold == GroundHold.None,
        BuildStepKinds.Fix => BuildStep.Moves(Step.Reach, laidBy.Hold) || laidBy.Sides.Contains(cell),
        BuildStepKinds.Room or BuildStepKinds.Enclosure => true,
        _ => false,
    };

    /// <summary>The history replayed by column, a removed block being a cut, skipping columns of several runs or held layers.</summary>
    public static IReadOnlyList<GroundStage> Replayed(IReadOnlyList<BuildStep> history, IReadOnlyList<ColumnSegment> columns,
                                                      IReadOnlySet<string>? held = null)
    {
        var runs = new Dictionary<(int X, int Z), List<(CourseSet Courses, BuildStep By)>>();
        var land = history.Count > 0 ? history[0].Columns.ToHashSet() : [];
        var stacked = columns.GroupBy(run => (run.X, run.Z))
            .Where(runs => runs.Skip(1).Any() || held?.Contains(runs.First().Layer) == true)
            .Select(runs => runs.Key).ToHashSet();
        var replayed = new List<GroundStage>(history.Count);
        for (var at = 0; at < history.Count; at++)
        {
            var step = history[at];
            var cut = new Dictionary<(int X, int Z), IReadOnlyList<BuildStep>>();
            foreach (var cell in step.Columns)
            {
                if (stacked.Contains(cell)) continue;
                if (!runs.TryGetValue(cell, out var standing)) runs[cell] = standing = [];
                if (step.Removed.TryGetValue(cell, out var removed)
                    && standing.Where(run => !run.Courses.Intersect(removed).IsEmpty).Select(run => run.By).Distinct().ToList() is { Count: > 0 } met)
                    cut[cell] = met;
                var taken = removed.Union(step.Courses.GetValueOrDefault(cell));
                for (var index = standing.Count - 1; index >= 0; index--)
                    if (standing[index].Courses.Except(taken) is var kept && kept != standing[index].Courses)
                        if (kept.IsEmpty) standing.RemoveAt(index);
                        else standing[index] = standing[index] with { Courses = kept };
                if (step.Courses.TryGetValue(cell, out var set)) standing.Add((set, step));
            }
            var last = at == history.Count - 1;
            replayed.Add(new GroundStage(step)
            {
                Cut = cut, Land = land,
                Columns = last ? [.. columns.Where(run => !stacked.Contains((run.X, run.Z)))] : null,
                Record = last
                    ? runs.Where(entry => entry.Value.Count > 0).ToDictionary(
                        entry => entry.Key,
                        entry => entry.Value.Aggregate(default(CourseSet), (courses, run) => courses.Union(run.Courses)))
                    : null,
            });
        }
        return replayed;
    }
}
