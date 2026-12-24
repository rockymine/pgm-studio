using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Lay;

/// <summary>What holds ground as it was laid, weakest first.</summary>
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

/// <summary>One move of a sketch's ground.</summary>
/// <param name="Kind">What moved it, of <see cref="GroundKinds"/>.</param>
/// <param name="Maker">The piece that moved it, or null for a whole pass.</param>
/// <param name="Part">The part of that piece, or null.</param>
public sealed record GroundMove(string Kind, PieceId? Maker = null, string? Part = null)
{
    private static readonly IReadOnlyDictionary<Column, CourseSet> None = new Dictionary<Column, CourseSet>();

    /// <summary>The name a build is cut after it by: <c>shape:wall</c>, <c>shape:hall roof</c> or the pass's own word.</summary>
    public string Name { get; init; } = Maker is { } maker ? NameOf(maker.Kind, maker.Unit, Part) : Kind;

    /// <summary>Per column, every course it set.</summary>
    public IReadOnlyDictionary<Column, CourseSet> Courses { get; init; } = None;

    /// <summary>Per column, the courses it took away.</summary>
    public IReadOnlyDictionary<Column, CourseSet> Removed { get; init; } = None;

    /// <summary>For a pass over every shape, the piece each run belongs to, a later one over an earlier.</summary>
    public IReadOnlyDictionary<Column, IReadOnlyList<ColumnPiece>> Owned { get; init; } =
        new Dictionary<Column, IReadOnlyList<ColumnPiece>>();

    /// <summary>For a pass over every shape, the piece each column was cut for.</summary>
    public IReadOnlyDictionary<Column, PieceId> CutFor { get; init; } = new Dictionary<Column, PieceId>();

    /// <summary>The flat shapes as drawn, before this move settles which of them holds a column.</summary>
    public IReadOnlyList<DrawnShape> Drawn { get; init; } = [];

    /// <summary>Every piece it moved ground for.</summary>
    public IEnumerable<PieceId> Pieces => Drawn.Select(shape => shape.Piece).Concat(Owned.Values.SelectMany(stack => stack).Select(run => run.Piece)).Concat(CutFor.Values).Concat(Maker is { } maker ? [maker] : []).Distinct();

    /// <summary>What holds the ground it laid; the modifier stack moves only ground nothing holds.</summary>
    public GroundHold Hold { get; init; }

    /// <summary>On a fix, the strongest hold whose ground it may move (<see cref="Moves"/>).</summary>
    public GroundHold Reach { get; init; }

    /// <summary>The columns a standing shape's lofted sides moved, outside its own outline.</summary>
    public IReadOnlySet<Column> Sides { get; init; } = new HashSet<Column>();

    /// <summary>Every column it set or took away a course in.</summary>
    public IEnumerable<Column> Columns => Courses.Keys.Union(Removed.Keys);

    /// <summary>The move setting what each column gains from its first before to its last after, and removing what it loses.</summary>
    public GroundMove Between(IEnumerable<(Column Cell, CourseSet Before, CourseSet After)> columns)
    {
        var moved = new Dictionary<Column, (CourseSet Before, CourseSet After)>();
        foreach (var (cell, before, after) in columns)
            moved[cell] = moved.TryGetValue(cell, out var known) ? (known.Before, after) : (before, after);
        var (set, removed) = (new Dictionary<Column, CourseSet>(), new Dictionary<Column, CourseSet>());
        foreach (var (cell, (before, after)) in moved)
        {
            if (after.Except(before) is { IsEmpty: false } added) set[cell] = added;
            if (before.Except(after) is { IsEmpty: false } taken) removed[cell] = taken;
        }
        return this with { Courses = set, Removed = removed };
    }

    /// <summary>Whether a move reaching <paramref name="reach"/> may take ground held by <paramref name="hold"/>.</summary>
    public static bool Moves(GroundHold reach, GroundHold hold) => hold <= reach;

    /// <summary>The name of a piece's move: its kind, its unit, and its part where it has several.</summary>
    public static string NameOf(string kind, string unit, string? part = null) => part is null ? $"{kind}:{unit}" : $"{kind}:{unit} {part}";

    /// <summary><paramref name="names"/> in order, each repeated one taking its count after it (<c>fix:contours #2</c>).</summary>
    public static List<string> Counted(IEnumerable<string> names)
    {
        var counted = new List<string>();
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            var count = seen[name] = seen.GetValueOrDefault(name) + 1;
            counted.Add(count == 1 ? name : $"{name} #{count}");
        }
        return counted;
    }
}
