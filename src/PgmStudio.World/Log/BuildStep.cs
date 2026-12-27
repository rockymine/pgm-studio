using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.World;

/// <summary>The blocks one part of a piece takes in one step, column by column.</summary>
/// <param name="Name">The part's name, or null for a piece of one part.</param>
/// <param name="Columns">Per column, the courses the part takes.</param>
public sealed record StepPart(string? Name, IReadOnlyDictionary<Column, CourseSet> Columns)
{
    /// <summary>The block it set there, or null where it took blocks away.</summary>
    public (int Id, int Data)? Block { get; init; }
}

/// <summary>One step of a build: what one operation of one piece did to the blocks.</summary>
/// <param name="Stage">The stage it ran in, a <see cref="BuildStages"/> word.</param>
/// <param name="Operation">What it did, a <see cref="BuildOperations"/> word.</param>
/// <param name="Piece">The piece it ran for.</param>
public sealed record BuildStep(string Stage, string Operation, PieceId Piece)
{
    /// <summary>The step's place in its record, counted from 0.</summary>
    public int Index { get; init; }

    /// <summary>The blocks each part laid, which the piece owns until a later step lays or removes them.</summary>
    public IReadOnlyList<StepPart> Laid { get; init; } = [];

    /// <summary>The blocks each part gave another material, whose owner stays.</summary>
    public IReadOnlyList<StepPart> Coloured { get; init; } = [];

    /// <summary>The blocks each part turned to air, which nothing owns after the step.</summary>
    public IReadOnlyList<StepPart> Removed { get; init; } = [];

    /// <summary>The ground move it was laid by, a repeated one counted (<c>fix:corners #2</c>), or null.</summary>
    public string? Move { get; init; }

    /// <summary>The counted name of its move where its fix ran before, else <see cref="Name"/>.</summary>
    public string Called => Piece.Kind == PieceKinds.Fix && Move?.Contains(" #", StringComparison.Ordinal) == true ? Move : Name;

    /// <summary>Whether what it lays may stand inside a house it does not belong to.</summary>
    public bool MayStandInside => StampParts.StandsInside(Stage, Piece.Kind);

    /// <summary>The step laying the same blocks <paramref name="by"/> away and <paramref name="up"/> courses higher.</summary>
    public BuildStep Moved(Column by, int up) => new(Stage, Operation, Piece)
    {
        Laid = [.. Laid.Select(part => part with { Columns = part.Columns.ToDictionary(column => column.Key.Shifted(by.X, by.Z), column => column.Value.Shifted(up)) })],
    };

    /// <summary>The step as a read prints it: its piece, with its one part or the stamp holding all its parts.</summary>
    public string Name => Laid.Concat(Coloured).Select(part => part.Name).Distinct().ToList() switch
    {
        [{ } only] => $"{Piece} {only}",
        [{ } first, ..] parts when StampParts.Outer(first) is { } outer && parts.All(part => StampParts.Within(part, outer)) => $"{Piece} {outer}",
        _ => $"{Piece}",
    };

    /// <summary>Every column the step laid, coloured or removed a block in.</summary>
    public IEnumerable<Column> Columns =>
        Laid.Concat(Coloured).Concat(Removed).SelectMany(part => part.Columns.Keys).Distinct();

    /// <summary>Every course of a column the step laid, coloured or removed.</summary>
    public CourseSet CoursesAt(Column cell) =>
        Laid.Concat(Coloured).Concat(Removed).Aggregate(default(CourseSet), (all, part) => all.Union(part.Columns.GetValueOrDefault(cell)));
}
