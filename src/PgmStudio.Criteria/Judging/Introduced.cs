using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>Names the step of the build log that brought a failed judgement in.</summary>
internal static class Introduced
{
    /// <summary>The step that last changed the named blocks, pieces or neighbours, or null.</summary>
    internal static BuildStep? By(Space space, Subject subject, Subject? against, IReadOnlyList<BlockPlace> where) =>
        Latest(where.Select(space.LastStepAt))
        ?? Latest([LastOf(space, subject.Piece), LastOf(space, against?.Piece)])
        ?? Latest(where.SelectMany(block => new[] { -1, 1 }, (block, up) => space.LastStepAt((block.X, block.Y + up, block.Z))));

    private static BuildStep? Latest(IEnumerable<BuildStep?> steps) => steps.OfType<BuildStep>().MaxBy(step => step.Index);

    private static BuildStep? LastOf(Space space, PieceId? piece) =>
        piece is { } held ? space.Record.Steps.LastOrDefault(step => step.Piece == held) : null;
}
