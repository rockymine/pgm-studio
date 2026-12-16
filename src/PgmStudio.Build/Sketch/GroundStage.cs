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

/// <summary>One step of a sketch ground's history as the <see cref="CheckStation.Ground"/> station reads it: the
/// step, what it cut, the land, and on the last step the ground's record as the history leaves it.
/// <para><b>Cut</b> — per column this step cut, the steps whose courses it took away.</para>
/// <para><b>Land</b> — the columns the first step laid.</para>
/// <para><b>Record</b> and <b>Columns</b> — stated on the last step only, over the columns the history is
/// replayed in: per column the lowest floor and the highest course the history leaves, and the solid run the
/// ground was built as.</para></summary>
public sealed record GroundStage(BuildStep Step)
{
    private static readonly IReadOnlyDictionary<(int X, int Z), IReadOnlyList<BuildStep>> NoCut =
        new Dictionary<(int X, int Z), IReadOnlyList<BuildStep>>();

    public IReadOnlyDictionary<(int X, int Z), IReadOnlyList<BuildStep>> Cut { get; init; } = NoCut;
    public IReadOnlySet<(int X, int Z)> Land { get; init; } = new HashSet<(int X, int Z)>();
    public IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)>? Record { get; init; }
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

    /// <summary>The steps of <paramref name="history"/> in order, each with what it cut and the land, and the
    /// last with the record and <paramref name="columns"/>: the history is replayed column by column, a span
    /// whose highest course stands being a cut and any other a raise. A column <paramref name="columns"/> holds
    /// more than one run in is not replayed, since the history keeps one span a column and cannot say which run
    /// a step moved, and nor is one holding a run of a layer in <paramref name="held"/>, a thing's layer seated after
    /// the steps; neither is in a <see cref="Cut"/>, the <see cref="Record"/> or the <see cref="Columns"/>.</summary>
    public static IReadOnlyList<GroundStage> Replayed(IReadOnlyList<BuildStep> history, IReadOnlyList<ColumnSegment> columns,
                                                      IReadOnlySet<string>? held = null)
    {
        var runs = new Dictionary<(int X, int Z), List<(int Floor, int TopCourse, BuildStep By)>>();
        var land = history.Count > 0 ? history[0].Courses.Keys.ToHashSet() : [];
        var stacked = columns.GroupBy(run => (run.X, run.Z))
            .Where(runs => runs.Skip(1).Any() || held?.Contains(runs.First().Layer) == true)
            .Select(runs => runs.Key).ToHashSet();
        var replayed = new List<GroundStage>(history.Count);
        for (var at = 0; at < history.Count; at++)
        {
            var step = history[at];
            var cut = new Dictionary<(int X, int Z), IReadOnlyList<BuildStep>>();
            foreach (var (cell, span) in step.Courses)
            {
                if (stacked.Contains(cell)) continue;
                if (!runs.TryGetValue(cell, out var standing)) runs[cell] = standing = [];
                var cuts = standing.Any(run => run.Floor <= span.TopCourse && span.TopCourse <= run.TopCourse);
                var met = standing.Where(run => run.Floor <= span.TopCourse && span.Floor <= run.TopCourse).ToList();
                foreach (var run in met)
                {
                    standing.Remove(run);
                    if (run.Floor < span.Floor) standing.Add((run.Floor, span.Floor - 1, run.By));
                    if (run.TopCourse > span.TopCourse) standing.Add((span.TopCourse + 1, run.TopCourse, run.By));
                }
                if (cuts) cut[cell] = [.. met.Select(run => run.By).Distinct()];
                else standing.Add((span.Floor, span.TopCourse, step));
            }
            var last = at == history.Count - 1;
            replayed.Add(new GroundStage(step)
            {
                Cut = cut, Land = land,
                Columns = last ? [.. columns.Where(run => !stacked.Contains((run.X, run.Z)))] : null,
                Record = last
                    ? runs.Where(entry => entry.Value.Count > 0).ToDictionary(
                        entry => entry.Key,
                        entry => (entry.Value.Min(run => run.Floor), entry.Value.Max(run => run.TopCourse)))
                    : null,
            });
        }
        return replayed;
    }
}
