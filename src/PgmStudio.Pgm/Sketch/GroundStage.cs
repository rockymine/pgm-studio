using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Sketch;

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

/// <summary>What laid a stage of a sketch ground: the drawn shapes together, one standing shape, one mesh, one
/// modifier, one fix, the play rooms together, or one part of an enclosure.</summary>
public enum GroundStageKind
{
    /// <summary>Every layer as its drawn shapes make it, the first stage.</summary>
    Drawn,
    /// <summary>One standing shape that is not a mesh.</summary>
    Standing,
    /// <summary>One mesh.</summary>
    Mesh,
    /// <summary>One modifier of the stack.</summary>
    Modifier,
    /// <summary>One fix of the ground the stages before it laid (<see cref="GroundFixes"/>).</summary>
    Fix,
    /// <summary>The play rooms stating a height, together.</summary>
    Rooms,
    /// <summary>One part of an enclosure: its floor, its void, its surround or its roof.</summary>
    Enclosure,
}

/// <summary>What holds a stage's ground as it was laid, weakest first: nothing; a line, a standing polyline that
/// holds (a crest, a road's band, a cliff's foot), which the last fix still evens; a structure, held ground nobody
/// is headed for (a solid, an enclosure's treads, cheek walls and walls); or a place, held ground a player is
/// headed for (a level shape, a held slab, a room, an enclosure's flat entry plate). No fix moves a structure or a
/// place.</summary>
public enum GroundHold
{
    /// <summary>Nothing holds it: the modifiers and the fixes move it.</summary>
    None,
    /// <summary>A standing line holds it.</summary>
    Line,
    /// <summary>A structure holds it.</summary>
    Structure,
    /// <summary>A place holds it.</summary>
    Place,
}

/// <summary>One stage of a sketch ground's history as the <see cref="CheckStation.Ground"/> station reads it:
/// its name and the courses it raised or cut per column, what laid it, and the ground's record as the stage
/// left it.
/// <para><b>Hold</b> — what holds this stage's ground as it was laid; the modifier stack moves only ground nothing
/// holds.</para>
/// <para><b>Reach</b> — on a fix, the strongest hold whose ground it may move (<see cref="Moves"/>).</para>
/// <para><b>Sides</b> — the columns a standing shape's lofted sides moved, outside its own outline.</para>
/// <para><b>Cut</b> — per column this stage cut, the stages whose courses it took away.</para>
/// <para><b>Land</b> — the columns the first stage laid.</para>
/// <para><b>Record</b> and <b>Columns</b> — stated on the last stage only, over the columns the history is
/// replayed in: per column the lowest floor and the highest course the history leaves, and the solid run the
/// ground was built as.</para></summary>
public sealed record GroundStage(
    string Stage, IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> Courses,
    GroundStageKind Kind, GroundHold Hold, IReadOnlySet<(int X, int Z)> Sides)
{
    /// <summary>The name of the stage the play rooms stating a height are laid as.</summary>
    public const string Rooms = "rooms";

    public GroundHold Reach { get; init; }

    /// <summary>Whether a stage reaching <paramref name="reach"/> may move ground a stage holding
    /// <paramref name="hold"/> laid: every hold up to its reach.</summary>
    public static bool Moves(GroundHold reach, GroundHold hold) => hold <= reach;

    private static readonly IReadOnlyDictionary<(int X, int Z), IReadOnlyList<GroundStage>> NoCut =
        new Dictionary<(int X, int Z), IReadOnlyList<GroundStage>>();

    public IReadOnlyDictionary<(int X, int Z), IReadOnlyList<GroundStage>> Cut { get; init; } = NoCut;
    public IReadOnlySet<(int X, int Z)> Land { get; init; } = new HashSet<(int X, int Z)>();
    public IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)>? Record { get; init; }
    public IReadOnlyList<ColumnSegment>? Columns { get; init; }

    /// <summary>Whether this stage may cut ground <paramref name="laidBy"/> laid at <paramref name="cell"/>. A
    /// mesh cuts none. Any other stage cuts its own ground and the drawn shapes'; a standing shape's outline
    /// cuts whatever it is stated over and its lofted sides no other standing shape's ground; a modifier cuts
    /// every ground nothing holds, a fix the ground its reach moves and the lofted sides of a held shape, and the
    /// rooms and an enclosure whatever they stand on.</summary>
    public bool Reads(GroundStage laidBy, (int X, int Z) cell) => Kind switch
    {
        GroundStageKind.Mesh => false,
        _ when ReferenceEquals(laidBy, this) || laidBy.Kind == GroundStageKind.Drawn => true,
        GroundStageKind.Standing => !Sides.Contains(cell),
        GroundStageKind.Modifier => laidBy.Hold == GroundHold.None,
        GroundStageKind.Fix => Moves(Reach, laidBy.Hold) || laidBy.Sides.Contains(cell),
        GroundStageKind.Rooms or GroundStageKind.Enclosure => true,
        _ => false,
    };

    /// <summary>The stages of <paramref name="history"/> in order, each with what it cut and the land, and the
    /// last with the record and <paramref name="columns"/>: the history is replayed column by column, a span
    /// whose highest course stands being a cut and any other a raise. A column <paramref name="columns"/> holds
    /// more than one run in is not replayed, since the history keeps one span a column and cannot say which run
    /// a stage moved, and nor is one holding a run of a layer in <paramref name="held"/>, a thing's layer seated after
    /// the stages; neither is in a <see cref="Cut"/>, the <see cref="Record"/> or the <see cref="Columns"/>.</summary>
    public static IReadOnlyList<GroundStage> Replayed(IReadOnlyList<GroundStage> history, IReadOnlyList<ColumnSegment> columns,
                                                      IReadOnlySet<string>? held = null)
    {
        var runs = new Dictionary<(int X, int Z), List<(int Floor, int TopCourse, GroundStage By)>>();
        var land = history.Count > 0 ? history[0].Courses.Keys.ToHashSet() : [];
        var stacked = columns.GroupBy(run => (run.X, run.Z))
            .Where(runs => runs.Skip(1).Any() || held?.Contains(runs.First().Layer) == true)
            .Select(runs => runs.Key).ToHashSet();
        var replayed = new List<GroundStage>(history.Count);
        for (var at = 0; at < history.Count; at++)
        {
            var stage = history[at];
            var cut = new Dictionary<(int X, int Z), IReadOnlyList<GroundStage>>();
            foreach (var (cell, span) in stage.Courses)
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
                else standing.Add((span.Floor, span.TopCourse, stage));
            }
            var last = at == history.Count - 1;
            replayed.Add(stage with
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
