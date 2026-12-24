using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>Asks the build log which pieces caused a failed judgement.</summary>
internal static class Causes
{
    private const int Most = 3;

    /// <summary>The largest causes, or the two ends where a distance failed; null where only the named place answers.</summary>
    /// <param name="space">The build judged.</param>
    /// <param name="criterion">The criterion that failed.</param>
    /// <param name="subject">The piece, region or map judged.</param>
    /// <param name="reading">What the measure answered.</param>
    /// <param name="where">The blocks the judgement names.</param>
    internal static IReadOnlyList<FoundCause>? Of(Space space, Criterion criterion, Subject subject, Reading reading, IReadOnlyList<BlockPlace> where)
    {
        var asked = CriteriaCatalogue.Measure(criterion);
        if (reading.InTheWay is { Count: > 0 } between)
        {
            var did = asked is { Measure: MeasureName.HeightDifference } ? CauseDeeds.Ground : CauseDeeds.InTheWay;
            return Largest(between, block => Laying(space, subject, block) is { } laid ? (laid.Piece, did) : null);
        }
        if (OfPosition(asked)) return Ends(space, subject, reading.Against, where) is { Count: > 0 } ends ? ends : null;
        if (OfSize(asked, subject)) return Middle(where) is { } drawn ? [new(subject.ToString(), CauseDeeds.Sized, At: [drawn.X, drawn.Z])] : null;

        var (dug, painted) = (OfDigging(asked), OfMaterial(asked));
        return Largest(where, block =>
            (dug ? Digging(space, subject, block) : painted ? Painting(space, block) : null) ?? Laying(space, subject, block));
    }

    private static bool OfPosition(MeasureAsked? asked) => asked
        is ({ Measure: MeasureName.Distance } and not { Way: MeasureWay.Steps, Value: MeasureValue.Count })
        or { Measure: MeasureName.Extent, Way: MeasureWay.Column, Value: MeasureValue.Count }
        or { Measure: MeasureName.Extent, Found: MeasuredPlaces.GapTowardFront or MeasuredPlaces.GapTowardHome };

    private static bool OfSize(MeasureAsked? asked, Subject subject) => subject.Kind == SubjectKind.Region && asked
        is { Measure: MeasureName.Extent, Way: MeasureWay.Along or MeasureWay.Across };

    private static bool OfDigging(MeasureAsked? asked) => asked
        is { Measure: MeasureName.Cover, Way: MeasureWay.Faces }
        or { Measure: MeasureName.Cover, Way: MeasureWay.Upwards or MeasureWay.Underneath, Value: MeasureValue.Count }
        or { Measure: MeasureName.Distance, Way: MeasureWay.Steps }
        or { Measure: MeasureName.HeightDifference, Way: MeasureWay.Along or MeasureWay.Across }
        or { Measure: MeasureName.HeightDifference, Found: MeasuredPlaces.ShapeEnd };

    private static bool OfMaterial(MeasureAsked? asked) => asked
        is { Measure: MeasureName.Cover, Value: MeasureValue.Ratio or MeasureValue.Least }
        or { Measure: MeasureName.Extent, Way: MeasureWay.Count, Value: MeasureValue.Ratio, Found: null };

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

    private static IReadOnlyList<FoundCause> Largest(IReadOnlyList<BlockPlace> blocks, Func<BlockPlace, (PieceId Piece, string Did)?> ask) =>
    [
        .. blocks.Select(ask).OfType<(PieceId Piece, string Did)>().GroupBy(cause => (cause.Piece.Identity, cause.Did))
            .Select(cause => new FoundCause($"{cause.Key.Identity.Kind}:{cause.Key.Identity.Unit}", cause.Key.Did, cause.Count(), blocks.Count))
            .OrderByDescending(cause => cause.Blocks).ThenBy(cause => cause.Piece, StringComparer.Ordinal).Take(Most),
    ];

    private static IReadOnlyList<FoundCause> Ends(Space space, Subject subject, Subject? against, IReadOnlyList<BlockPlace> where)
    {
        if (subject.Kind == SubjectKind.Map || (Standing(space, subject) ?? Middle(where)) is not { } at) return [];
        var ends = new List<FoundCause> { new(subject.ToString(), CauseDeeds.Stands, At: [at.X, at.Z]) };
        if (against is { } other && Standing(space, other) is { } there) ends.Add(new(other.ToString(), CauseDeeds.Stands, At: [there.X, there.Z]));
        return ends;
    }

    private static Column? Standing(Space space, Subject subject) =>
        subject.Piece is not { } piece ? null
        : subject.BlocksIn(space.Record) is { Count: > 0 } own ? Columns.Of(own.Keys).Middle
        : space.Drawn && space.Stood.FirstOrDefault(place => place.Subject.Piece == piece) is { } stood ? Middle(stood.Blocks) : null;

    private static Column? Middle(IReadOnlyList<BlockPlace> blocks) =>
        blocks.Count == 0 ? null : Columns.Of(blocks.Select(block => block.Column)).Middle;
}
