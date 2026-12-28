using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>Names the step of the build log that brought a failed judgement in.</summary>
internal static class Introduced
{
    /// <summary>The last step to change a named block, not before its pieces came, or null.</summary>
    internal static BuildStep? By(Space space, Subject subject, Subject? against, IReadOnlyList<BlockPlace> where) =>
        Latest([.. where.Select(space.LastStepAt), FirstOf(space, subject.Piece), FirstOf(space, against?.Piece)])
        ?? Latest(where.SelectMany(block => new[] { -1, 1 }, (block, up) => space.LastStepAt((block.X, block.Y + up, block.Z))));

    private static BuildStep? FirstOf(Space space, PieceId? piece) =>
        piece is { } held ? space.Record.Steps.FirstOrDefault(step => step.Piece == held) : null;

    private static BuildStep? Latest(IEnumerable<BuildStep?> steps) => steps.OfType<BuildStep>().MaxBy(step => step.Index);
}
