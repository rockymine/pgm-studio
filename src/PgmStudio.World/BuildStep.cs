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
    private static readonly IReadOnlyDictionary<(int X, int Z), ColumnClaim> NoClaims =
        new Dictionary<(int X, int Z), ColumnClaim>();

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

    /// <summary>Per column, the last thing the step claimed it for: what stands on top there.</summary>
    public IReadOnlyDictionary<(int X, int Z), ColumnClaim> Claims { get; init; } = NoClaims;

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

/// <summary>One column a step claimed: the pass it claimed it as and the thing that claimed it, null for the terrain
/// and for a stamp that identified nothing.</summary>
/// <param name="Pass">The pass the column was claimed as.</param>
/// <param name="Owner">The thing that claimed it.</param>
public readonly record struct ColumnClaim(ProvenancePass Pass, StampId? Owner);
