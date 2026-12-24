using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>Asks the build log which pieces caused a failed judgement.</summary>
internal static class Causes
{
    private const int Most = 3;

    /// <summary>The largest causes, or the two ends of a distance; null where the piece itself or its place answers.</summary>
    /// <param name="space">The build judged.</param>
    /// <param name="criterion">The criterion that failed.</param>
    /// <param name="subject">The piece, region or map judged.</param>
    /// <param name="reading">What the measure answered.</param>
    /// <param name="where">The blocks the judgement names.</param>
    internal static IReadOnlyList<FoundCause>? Of(Space space, Criterion criterion, Subject subject, Reading reading, IReadOnlyList<BlockPlace> where)
    {
        if (reading.InTheWay is { Count: > 0 } between)
        {
            var did = criterion.Reads is { Measure: MeasureName.HeightDifference } ? CauseDeeds.Ground : CauseDeeds.InTheWay;
            return Largest(subject, between, block => Laying(space, subject, block) is { } laid ? (laid.Piece, did) : null);
        }
        return MeasureCatalogue.Cause(criterion.Relation, criterion.Reads) switch
        {
            LogQuestion.Position => Ends(space, subject, reading.Against, where),
            LogQuestion.Size => subject.Kind == SubjectKind.Region && Middle(where) is { } at ? [new(subject.Stated, CauseDeeds.Sized, At: [at.X, at.Z])] : null,
            LogQuestion.Digger => Largest(subject, where, block => Digging(space, subject, block) ?? Laying(space, subject, block)),
            LogQuestion.Painter => Largest(subject, where, block => Painting(space, block) ?? Laying(space, subject, block)),
            LogQuestion.Owner => Largest(subject, where, block => Laying(space, subject, block)),
            _ => null,
        };
    }

    private static (PieceId, string)? Digging(Space space, Subject subject, BlockPlace block) =>
        BlockStep.Faces.Select(step => space.TakenAt(step.From(block)))
            .FirstOrDefault(loss => loss is { How: Taken.Removed, By.Piece: var by } && by.Kind != PieceKinds.Fix && by != subject.Piece) is { } dug
            ? (dug.By.Piece, CauseDeeds.DugBeside) : null;

    private static (PieceId, string)? Painting(Space space, BlockPlace block) =>
        space.Record.BlockAt(block.X, block.Y, block.Z)?.Coloured?.Piece is { } painter ? (painter, CauseDeeds.Painted) : null;

    private static (PieceId Piece, string)? Laying(Space space, Subject subject, BlockPlace block)
    {
        var owner = space.Record.BlockAt(block.X, block.Y, block.Z)?.Piece is { } held ? space.Record.WholePieceOf(held) : (PieceId?)null;
        if (owner is { } own && own == subject.Piece) return (own, CauseDeeds.Laid);
        var lost = space.TakenAt(block);
        if (lost is not null && lost.By.Piece.Kind != PieceKinds.Fix && space.Record.WholePieceOf(lost.By.Piece) != subject.Piece && (owner is null || lost.Piece == subject.Piece)) return (lost.By.Piece, CauseDeeds.Took);
        if (owner is { Kind: PieceKinds.Fix }) owner = lost?.Piece;
        return owner is { } laid ? (laid, CauseDeeds.Laid) : null;
    }

    private static IReadOnlyList<FoundCause>? Largest(Subject subject, IReadOnlyList<BlockPlace> blocks, Func<BlockPlace, (PieceId Piece, string Did)?> ask)
    {
        var found = blocks.Select(ask).OfType<(PieceId Piece, string Did)>().GroupBy(cause => (Piece: cause.Piece.At(0), cause.Did)).ToList();
        if (found.Count > 0 && found.All(cause => cause.Key.Piece == subject.Piece?.At(0))) return null;
        return
        [
            .. found.Select(cause => new FoundCause(cause.Key.Piece.Stated, cause.Key.Did, cause.Count(), blocks.Count))
                .OrderByDescending(cause => cause.Blocks).ThenBy(cause => cause.Piece, StringComparer.Ordinal).Take(Most),
        ];
    }

    private static IReadOnlyList<FoundCause>? Ends(Space space, Subject subject, Subject? against, IReadOnlyList<BlockPlace> where)
    {
        if (subject.Kind == SubjectKind.Map || (Standing(space, subject) ?? Middle(where)) is not { } at) return null;
        var ends = new List<FoundCause> { new(subject.Stated, CauseDeeds.Stands, At: [at.X, at.Z]) };
        if (against is { } other && Standing(space, other) is { } there) ends.Add(new(other.Stated, CauseDeeds.Stands, At: [there.X, there.Z]));
        return ends;
    }

    private static Column? Standing(Space space, Subject subject) =>
        subject.Piece is not { } piece ? null
        : subject.BlocksIn(space.Record) is { Count: > 0 } own ? Columns.Of(own.Keys).Middle
        : space.Drawn && space.Stood.FirstOrDefault(place => place.Subject.Piece == piece) is { } stood ? Middle(stood.Blocks) : null;

    private static Column? Middle(IReadOnlyList<BlockPlace> blocks) =>
        blocks.Count == 0 ? null : Columns.Of(blocks.Select(block => block.Column)).Middle;
}
