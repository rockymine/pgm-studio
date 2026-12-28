using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>Names the step of the build log that brought a failed judgement in.</summary>
internal static class Introduced
{
    /// <summary>The last step to lay or take a block the judgement names, else the last step of its pieces, else the
    /// last step on a block over or under one, else null.</summary>
    /// <param name="space">The build judged.</param>
    /// <param name="subject">The piece, region or map judged.</param>
    /// <param name="against">What the subject was measured to, or null.</param>
    /// <param name="where">The blocks the judgement names.</param>
    internal static BuildStep? By(Space space, Subject subject, Subject? against, IReadOnlyList<BlockPlace> where) =>
        Latest(where.Select(space.LastStepAt))
        ?? Latest([LastOf(space, subject.Piece), LastOf(space, against?.Piece)])
        ?? Latest(where.SelectMany(block => new[] { -1, 1 }, (block, up) => space.LastStepAt((block.X, block.Y + up, block.Z))));

    private static BuildStep? Latest(IEnumerable<BuildStep?> steps) => steps.OfType<BuildStep>().MaxBy(step => step.Index);

    private static BuildStep? LastOf(Space space, PieceId? piece) =>
        piece is { } held ? space.Record.Steps.LastOrDefault(step => step.Piece == held) : null;
}
