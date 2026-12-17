using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.World;

/// <summary>What holds a step's ground as it was laid, weakest first: nothing; a line, a standing polyline that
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

/// <summary>One step of a build: what laid it, the courses it wrote per column, and the columns and ground it claimed.</summary>
/// <param name="Stage">What the build record names the step.</param>
/// <param name="Kind">What laid it, a <see cref="BuildStepKinds"/> word.</param>
/// <param name="Courses">Per column, the lowest and the highest course the step set.</param>
public sealed record BuildStep(
    string Stage, string Kind, IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> Courses)
{
    private static readonly IReadOnlySet<(int X, int Z)> NoSides = new HashSet<(int X, int Z)>();
    private static readonly IReadOnlyDictionary<(int X, int Z), IReadOnlyList<ColumnClaim>> NoStacks =
        new Dictionary<(int X, int Z), IReadOnlyList<ColumnClaim>>();

    private static readonly IReadOnlyDictionary<(string Layer, int X, int Z), ColumnClaim> NoHolds =
        new Dictionary<(string Layer, int X, int Z), ColumnClaim>();

    /// <summary>The thing that laid the step, where one did.</summary>
    public string? Thing { get; init; }

    /// <summary>The part of that thing, so the steps of one enclosure are one lookup.</summary>
    public string? Part { get; init; }

    /// <summary>What holds the ground the step laid; the modifier stack moves only ground nothing holds.</summary>
    public GroundHold Hold { get; init; }

    /// <summary>On a fix, the strongest hold whose ground it may move (<see cref="Moves"/>).</summary>
    public GroundHold Reach { get; init; }

    /// <summary>The columns a standing shape's lofted sides moved, outside its own outline.</summary>
    public IReadOnlySet<(int X, int Z)> Sides { get; init; } = NoSides;

    /// <summary>Per column, every claim the step made there in claim order, each with the courses it owns where known.</summary>
    public IReadOnlyDictionary<(int X, int Z), IReadOnlyList<ColumnClaim>> Stacks { get; init; } = NoStacks;

    /// <summary>Per column, the last claim the step made there.</summary>
    public IReadOnlyDictionary<(int X, int Z), ColumnClaim> Claims => Stacks.ToDictionary(stack => stack.Key, stack => stack.Value[^1]);

    /// <summary>Per layer and column, the thing holding the ground there when the step closed, the empty layer the top.</summary>
    public IReadOnlyDictionary<(string Layer, int X, int Z), ColumnClaim> Holds { get; init; } = NoHolds;

    /// <summary>Whether the step is one of the ground's own history, laid by the sketch.</summary>
    public bool OfTheGround => BuildStepKinds.OfTheGround.Contains(Kind);

    /// <summary>Whether a step reaching <paramref name="reach"/> may move ground a step holding
    /// <paramref name="hold"/> laid: every hold up to its reach.</summary>
    public static bool Moves(GroundHold reach, GroundHold hold) => hold <= reach;

    /// <summary>The step with the thing and part that laid it, where one did: <c>enclose hall (hall treads)</c>.</summary>
    public string Named => Thing is null ? Stage : Part is null ? $"{Stage} ({Thing})" : $"{Stage} ({Thing} {Part})";
}

/// <summary>One claim of a column: the pass, the thing that claimed it, its part, and the courses it owns there where known.</summary>
/// <param name="Pass">The pass the column was claimed as.</param>
/// <param name="Owner">The thing that claimed it, or null for the terrain.</param>
/// <param name="Courses">Every course the thing owns there, or null where unknown.</param>
/// <param name="Part">The thing's part laid there, or null.</param>
/// <param name="Aloft">Whether the thing floats there, resting on nothing.</param>
public readonly record struct ColumnClaim(ProvenancePass Pass, StampId? Owner, CourseSet? Courses = null, string? Part = null, bool Aloft = false)
{
    /// <summary>The lowest and highest course the thing owns there, or null where unknown.</summary>
    public (int Floor, int TopCourse)? Span => Courses is { IsEmpty: false } courses ? (courses.Lowest, courses.Highest) : null;
}
