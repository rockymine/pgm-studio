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
    /// <summary>The step's place in its record, counted from 0.</summary>
    public int Index { get; init; }

    /// <summary>The blocks each part laid, which the piece owns until a later step lays or removes them.</summary>
    public IReadOnlyList<StepPart> Laid { get; init; } = [];

    /// <summary>The blocks each part gave another material, whose owner stays.</summary>
    public IReadOnlyList<StepPart> Coloured { get; init; } = [];

    /// <summary>The blocks each part turned to air, which nothing owns after the step.</summary>
    public IReadOnlyList<StepPart> Removed { get; init; } = [];

    /// <summary>Whether what it lays may stand inside a house it does not belong to.</summary>
    public bool MayStandInside => StandsInside(Stage, Piece);

    /// <summary>Whether a piece laid in <paramref name="stage"/> may stand inside any house: what the match is played with, or a chest.</summary>
    public static bool StandsInside(string stage, PieceId piece) => stage == BuildStages.GamePieces || piece.Kind == PieceKinds.Chest;

    /// <summary>The step as a read prints it: its piece, with its one part or the stamp holding all its parts.</summary>
    public string Name => Laid.Concat(Coloured).Select(part => part.Name).ToList() switch
    {
        [{ } only] => $"{Piece} {only}",
        [{ } first, ..] parts when StampParts.Outer(first) is { } outer && parts.All(part => StampParts.Within(part, outer)) => $"{Piece} {outer}",
        _ => $"{Piece}",
    };

    /// <summary>Every column the step laid, coloured or removed a block in.</summary>
    public IEnumerable<(int X, int Z)> Columns =>
        Laid.Concat(Coloured).Concat(Removed).SelectMany(part => part.Columns.Keys).Distinct();

    /// <summary>Every course of a column the step laid, coloured or removed.</summary>
    public CourseSet CoursesAt((int X, int Z) cell) =>
        Laid.Concat(Coloured).Concat(Removed).Aggregate(default(CourseSet), (all, part) => all.Union(part.Columns.GetValueOrDefault(cell)));
}
