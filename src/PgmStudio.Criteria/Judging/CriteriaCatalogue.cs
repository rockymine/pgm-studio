using PgmStudio.Measures;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>Every criterion the studio judges a built map by, each stated once with what it reads and the limits it holds.</summary>
public static class CriteriaCatalogue
{
    /// <summary>Every criterion, grouped as their classes list them.</summary>
    public static readonly IReadOnlyList<Criterion> All =
    [
        .. RecordCriteria.All, .. BlockCriteria.All, .. PieceCriteria.All, .. HouseCriteria.All, .. ObserverCriteria.All,
        .. EnclosureCriteria.All, .. ChestCriteria.All, .. SymmetryCriteria.All, .. PathCriteria.All, .. WoolRoomCriteria.All,
        .. SpawnCriteria.All, .. ScoreBoxCriteria.All, .. WallCriteria.All, .. NeckCriteria.All, .. GroundCriteria.All, .. PlacementCriteria.All,
        .. TreeCriteria.All, .. BuildZoneCriteria.All, .. StatementCriteria.All, .. SpacingCriteria.All, .. AlignmentCriteria.All,
        .. GoalSightCriteria.All, .. GoalPlaceCriteria.All, .. LossCriteria.All, .. WalkCriteria.All, .. StepCriteria.All, .. PastCriteria.All,
        .. LayoutCriteria.All,
        .. GoalBlockCriteria.All,
    ];

    /// <summary>Every judgement of the catalogue on <paramref name="space"/>.</summary>
    public static IReadOnlyList<Judgement> Judge(Space space) => Judge(space, All);

    /// <summary>The judgements of <paramref name="criteria"/>; one whose measure needs what the space lacks gives none.</summary>
    public static IReadOnlyList<Judgement> Judge(Space space, params IReadOnlyList<Criterion> criteria)
    {
        var asked = criteria.ToHashSet();
        return [.. All.Where(asked.Contains).SelectMany(criterion => OnceAProp(Criteria.Judge.Ask(space, criterion)))];
    }

    /// <summary>Every criterion <paramref name="piece"/> fails on a build that holds it, in the order they are asked.</summary>
    public static IEnumerable<Judgement> AtPlacement(Space space, Piece piece) =>
        All.Where(criterion => !MeasureCatalogue.OverEveryPiece(criterion.Reads) && !MeasureCatalogue.OverEveryPiece(criterion.Over) && criterion.Subject.Kind == SubjectKind.Piece && criterion.Subject.Word == piece.Id.Kind)
            .SelectMany(criterion => Criteria.Judge.Ask(space, criterion, piece.Id)).Where(judgement => !judgement.Met);

    private static IEnumerable<Judgement> OnceAProp(IEnumerable<Judgement> judgements) =>
        judgements.GroupBy(judgement => judgement.Prop)
            .SelectMany(images => images.Key is null ? images : images.OrderBy(judgement => judgement.Met).Take(1));

    /// <summary>The measure kind or named relation a criterion reads, or null where the catalogue holds no such name.</summary>
    public static string? Measure(Criterion criterion) =>
        criterion.Reads is not { } reads ? null
        : MeasureCatalogue.Named.FirstOrDefault(relation => relation.Name == reads) is { } relation ? $"{relation.Measure} {relation.Kind}"
        : MeasureCatalogue.All.Any(kind => $"{kind.Measure} {kind.Kind}" == reads) ? reads
        : null;
}
