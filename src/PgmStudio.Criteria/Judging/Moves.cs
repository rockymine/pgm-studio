using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>Finds the moves of a prop that settle a failed judgement, each asked again at the new place.</summary>
public static class Moves
{
    private const int Reach = 16;

    private const int Most = 3;

    private static readonly Side[] Sides = [Side.South, Side.North, Side.East, Side.West];

    /// <summary>The height that stands a floating prop, then the nearest settling moves.</summary>
    /// <param name="space">The space the judgement read.</param>
    /// <param name="criterion">What the moved prop is asked.</param>
    /// <param name="subject">What it was asked of.</param>
    /// <param name="reading">The answer that failed.</param>
    internal static IReadOnlyList<DocumentEdit> Of(Space space, Criterion criterion, Subject subject, Reading reading)
    {
        if (space.Drawn || criterion.Reads is { Found: MeasuredPlaces.Missing } || MeasureCatalogue.Cause(criterion.Relation, criterion.Reads) is LogQuestion.Size or LogQuestion.None) return [];
        var props = Involved(space, subject, reading).Select(piece => piece.At(0)).Distinct().Select(piece => MovedProp.Of(space, piece)).OfType<MovedProp>().ToList();
        var lowered = Lowering(space, criterion, subject, reading, props) is { } edit ? (IReadOnlyList<DocumentEdit>)[edit] : [];
        return [.. lowered, .. Settling(space, criterion, subject, reading, props).DistinctBy(move => (move.Prop, move.Side)).Take(Most - lowered.Count).Select(move => Edit(move.Prop, move.Side, move.Blocks))];
    }

    private static DocumentEdit? Lowering(Space space, Criterion criterion, Subject subject, Reading reading, IReadOnlyList<MovedProp> props)
    {
        if (reading.Air is not { } air || subject.Piece is not { Kind: PieceKinds.Object or PieceKinds.Chest } piece
            || props.FirstOrDefault(prop => prop.Drawn.Id == piece.At(0)) is not { Drawn.Placement.Height: Height.Absolute held } floating
            || floating.Lowered(air) is not { } moved) return null;
        var told = floating.Images.SelectMany(image => Failing(space, image)).Select(judgement => judgement.Criterion.Name).ToHashSet();
        var loose = (reading.Where ?? []).ToHashSet();
        if (space.Record.BlocksOf(piece).Any(column => column.Value.Courses().Any(y => !loose.Contains((column.Key.X, y, column.Key.Z))))
            || !floating.Images.All(image => Failing(moved, image).All(judgement => judgement.Criterion.Verdict != Severity.Decline && told.Contains(judgement.Criterion.Name)))) return null;
        var (path, at) = ($"dressing.props[{piece.Unit}].height", held.Y - air);
        return DocumentEdit.Of(DocumentNames.Layout, path, DocumentEdit.Set, new { at },
            $"set `{path}` to `{{\"at\": {at}}}`, {Wording.Count(air, "block")} lower");
    }

    private static IEnumerable<PieceId> Involved(Space space, Subject subject, Reading reading) =>
        new[] { subject.Piece, reading.Against?.Piece }.OfType<PieceId>()
            .Concat((reading.InTheWay ?? []).Select(block => space.Record.BlockAt(block.X, block.Y, block.Z)?.Piece).OfType<PieceId>().Select(space.Record.WholePieceOf));

    private static IEnumerable<(Piece Prop, Side Side, int Blocks)> Settling(Space space, Criterion criterion, Subject subject, Reading reading, IReadOnlyList<MovedProp> props)
    {
        var told = props.ToDictionary(prop => prop, prop => prop.Images.SelectMany(image => Failing(space, image)).Select(judgement => judgement.Criterion.Name).ToHashSet());
        return from blocks in Enumerable.Range(1, Reach)
               from prop in props
               from side in Sides
               let moved = prop.At(new Column(0, 0).Toward(side, blocks))
               where moved is not null && Settles(moved, criterion, subject, reading.Against?.Piece, prop.Drawn.Id)
                   && prop.Images.All(image => Failing(moved, image).All(judgement => judgement.Criterion.Verdict != Severity.Decline && told[prop].Contains(judgement.Criterion.Name)))
               select (prop.Drawn, side, blocks);
    }

    private static IEnumerable<Judgement> Failing(Space space, Piece image) =>
        CriteriaCatalogue.OfPlacement(space, image).SelectMany(criterion => Judge.Plainly(space, criterion, image.Id)).Where(judgement => !judgement.Met);

    private static bool Settles(Space moved, Criterion criterion, Subject subject, PieceId? against, PieceId prop)
    {
        var judged = Judge.Plainly(moved, criterion, subject.Piece).ToList();
        return judged.Count > 0 && !judged.Any(judgement => !judgement.Met && judgement.Subject.Piece == subject.Piece
            && (subject.Piece?.At(0) == prop || against?.At(0) != prop || judgement.Against?.Piece?.At(0) == prop));
    }

    private static DocumentEdit Edit(Piece prop, Side side, int blocks)
    {
        var (at, path) = (prop.Placement.Frame.Origin.Toward(side, blocks), $"dressing.props[{prop.Id.Unit}]");
        return DocumentEdit.Of(DocumentNames.Layout, path, DocumentEdit.Move, new { x = at.X, z = at.Z },
            $"move `{path}` {Wording.Count(blocks, "block")} {side.ToString().ToLowerInvariant()} to ({at.X}, {at.Z})");
    }
}
