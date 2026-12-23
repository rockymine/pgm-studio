using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.World;

/// <summary>The blocks one part of a piece takes in one step, column by column.</summary>
/// <param name="Name">The part's name, or null for a piece of one part.</param>
/// <param name="Columns">Per column, the courses the part takes.</param>
public sealed record StepPart(string? Name, IReadOnlyDictionary<(int X, int Z), CourseSet> Columns);

/// <summary>One step of a build: what one operation of one piece did to the blocks.</summary>
/// <param name="Stage">The stage it ran in, a <see cref="BuildStages"/> word.</param>
/// <param name="Operation">What it did, a <see cref="BuildOperations"/> word.</param>
/// <param name="Piece">The piece it ran for.</param>
public sealed record BuildStep(string Stage, string Operation, PieceId Piece)
{
    private static readonly IReadOnlyDictionary<(int X, int Z), CourseSet> None = new Dictionary<(int X, int Z), CourseSet>();

    /// <summary>The step's place in its record, counted from 0.</summary>
    public int Index { get; init; }

    /// <summary>The blocks each part laid, which the piece owns until a later step lays or removes them.</summary>
    public IReadOnlyList<StepPart> Laid { get; init; } = [];

    /// <summary>The blocks each part gave another material, whose owner stays.</summary>
    public IReadOnlyList<StepPart> Coloured { get; init; } = [];

    /// <summary>Per column, the blocks the step turned to air, which nothing owns after it.</summary>
    public IReadOnlyDictionary<(int X, int Z), CourseSet> Removed { get; init; } = None;

    /// <summary>The step as a read prints it: its piece, with the one part it took or the stamp all its parts are set in under.</summary>
    public string Name => Laid.Concat(Coloured).Select(part => part.Name).ToList() switch
    {
        [{ } only] => $"{Piece} {only}",
        [{ } first, ..] parts when StampParts.Outer(first) is { } outer && parts.All(part => StampParts.Within(part, outer)) => $"{Piece} {outer}",
        _ => $"{Piece}",
    };

    /// <summary>Every column the step laid, coloured or removed a block in.</summary>
    public IEnumerable<(int X, int Z)> Columns =>
        Laid.Concat(Coloured).SelectMany(part => part.Columns.Keys).Concat(Removed.Keys).Distinct();

    /// <summary>Every course of a column the step laid, coloured or removed.</summary>
    public CourseSet CoursesAt((int X, int Z) cell) =>
        Laid.Concat(Coloured).Aggregate(Removed.GetValueOrDefault(cell), (all, part) => all.Union(part.Columns.GetValueOrDefault(cell)));
}
