using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.World;

/// <summary>What holds a step's ground as it was laid, weakest first.</summary>
public enum GroundHold
{
    /// <summary>Nothing holds it: the modifiers and the fixes move it.</summary>
    None,
    /// <summary>A standing line holds it, such as a crest or a road's band, and the last fix still evens it.</summary>
    Line,
    /// <summary>A structure holds it, such as a solid or an enclosure's walls, and no fix moves it.</summary>
    Structure,
    /// <summary>A place a player heads for holds it, such as a room, and no fix moves it.</summary>
    Place,
}

/// <summary>One step of a build: what laid it, the courses it wrote per column, and the columns and ground it claimed.</summary>
/// <param name="Stage">What the build record names the step.</param>
/// <param name="Kind">What laid it, a <see cref="BuildStepKinds"/> word.</param>
/// <param name="Courses">Per column, every course the step set.</param>
public sealed record BuildStep(
    string Stage, string Kind, IReadOnlyDictionary<(int X, int Z), CourseSet> Courses)
{
    private static readonly IReadOnlySet<(int X, int Z)> NoSides = new HashSet<(int X, int Z)>();
    private static readonly IReadOnlyDictionary<(int X, int Z), IReadOnlyList<ColumnClaim>> NoStacks =
        new Dictionary<(int X, int Z), IReadOnlyList<ColumnClaim>>();
    private static readonly IReadOnlyDictionary<(int X, int Z), CourseSet> NoneRemoved = new Dictionary<(int X, int Z), CourseSet>();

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

    /// <summary>Per column, the blocks the step removed, which no claim owns after it.</summary>
    public IReadOnlyDictionary<(int X, int Z), CourseSet> Removed { get; init; } = NoneRemoved;

    /// <summary>Every column the step set or removed a block in.</summary>
    public IEnumerable<(int X, int Z)> Columns => Courses.Keys.Union(Removed.Keys);

    /// <summary>The step setting what each column gains between its first before and last after, and removing what it loses.</summary>
    public static BuildStep Between(string stage, string kind,
                                    IEnumerable<((int X, int Z) Cell, CourseSet Before, CourseSet After)> columns)
    {
        var moved = new Dictionary<(int X, int Z), (CourseSet Before, CourseSet After)>();
        foreach (var (cell, before, after) in columns)
            moved[cell] = moved.TryGetValue(cell, out var known) ? (known.Before, after) : (before, after);
        var (set, removed) = (new Dictionary<(int X, int Z), CourseSet>(), new Dictionary<(int X, int Z), CourseSet>());
        foreach (var (cell, (before, after)) in moved)
        {
            if (after.Except(before) is { IsEmpty: false } added) set[cell] = added;
            if (before.Except(after) is { IsEmpty: false } taken) removed[cell] = taken;
        }
        return new BuildStep(stage, kind, set) { Removed = removed };
    }

    /// <summary>Per column, the last claim the step made there.</summary>
    public IReadOnlyDictionary<(int X, int Z), ColumnClaim> Claims => Stacks.ToDictionary(stack => stack.Key, stack => stack.Value[^1]);

    /// <summary>Whether the step is one of the ground's own history, laid by the sketch.</summary>
    public bool OfTheGround => BuildStepKinds.OfTheGround.Contains(Kind);

    /// <summary>Whether a step reaching <paramref name="reach"/> may move ground held by <paramref name="hold"/>.</summary>
    public static bool Moves(GroundHold reach, GroundHold hold) => hold <= reach;

    /// <summary>The step with the thing and part that laid it, where one did: <c>enclose hall (hall treads)</c>.</summary>
    public string Named => Thing is null ? Stage : Part is null ? $"{Stage} ({Thing})" : $"{Stage} ({Thing} {Part})";
}

/// <summary>One claim of a column: the thing that claimed it, its part, and the courses it owns there where known.</summary>
/// <param name="Owner">The thing that claimed it, or null for the terrain.</param>
/// <param name="Courses">Every course the thing owns there, or null where unknown.</param>
/// <param name="Part">The thing's part laid there, or null.</param>
public readonly record struct ColumnClaim(PieceId? Owner, CourseSet? Courses = null, string? Part = null)
{
    /// <summary>The lowest and highest course the thing owns there, or null where unknown.</summary>
    public (int Floor, int TopCourse)? Span => Courses is { IsEmpty: false } courses ? (courses.Lowest, courses.Highest) : null;

    /// <summary>Whether the claim is the ground's: no owner, or an owner of a <see cref="PieceKinds.OfTheGround"/> kind.</summary>
    public bool OfTheGround => Owner is not { } owner || Array.IndexOf(PieceKinds.OfTheGround, owner.Kind) >= 0;

    /// <summary>Whether the claim is a built thing's: <see cref="BuiltBy"/> its owner.</summary>
    public bool Built => Owner is { } owner && BuiltBy(owner);

    /// <summary>Whether <paramref name="owner"/> builds a body: a kind of neither the ground, the grown dressing nor a schematic.</summary>
    public static bool BuiltBy(PieceId owner) =>
        Array.IndexOf(PieceKinds.OfTheGround, owner.Kind) < 0 && Array.IndexOf(PieceKinds.Grown, owner.Kind) < 0
        && owner.Kind != PieceKinds.Schematic;
}
