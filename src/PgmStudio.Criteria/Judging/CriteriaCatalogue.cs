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
        .. SpawnCriteria.All, .. ScoreBoxCriteria.All, .. WallCriteria.All, .. NeckCriteria.All, .. GroundCriteria.All, .. SurfaceCriteria.All, .. SlopeCriteria.All, .. PlacementCriteria.All,
        .. PlacedCriteria.All, .. TreeCriteria.All, .. BoulderCriteria.All, .. BuildZoneCriteria.All, .. StatementCriteria.All, .. SpacingCriteria.All, .. AlignmentCriteria.All,
        .. GoalSightCriteria.All, .. GoalPlaceCriteria.All, .. VoidGoalCriteria.All, .. LossCriteria.All, .. WalkCriteria.All, .. StepCriteria.All, .. PastCriteria.All, .. WayCriteria.All,
        .. LayoutCriteria.All,
        .. GoalBlockCriteria.All, .. GoalGroundCriteria.All, .. JointCriteria.All, .. DockCriteria.All, .. SizeCriteria.All, .. HeightCriteria.All, .. RoomPlaceCriteria.All, .. PlayCriteria.All,
    ];

    /// <summary>Every criterion, with <paramref name="rows"/> standing where the piece criteria stand.</summary>
    public static IReadOnlyList<Criterion> With(IReadOnlyList<Criterion> rows) =>
        [.. All.Where(criterion => !PlacedCriteria.All.Contains(criterion) || rows.Contains(criterion)), .. rows.Where(row => !PlacedCriteria.All.Contains(row))];

    /// <summary>Every judgement of the catalogue on <paramref name="space"/>.</summary>
    public static IReadOnlyList<Judgement> Judge(Space space) => Judge(space, All);

    /// <summary>The judgements of <paramref name="criteria"/>; one whose measure needs what the space lacks gives none.</summary>
    public static IReadOnlyList<Judgement> Judge(Space space, params IReadOnlyList<Criterion> criteria)
    {
        var asked = criteria.ToHashSet();
        var own = asked.Contains(PlacedCriteria.PieceOverGround) ? space.Layout?.Distances ?? [] : [];
        var losses = asked.Contains(PlacedCriteria.PieceOverGround) ? space.Layout?.Losses ?? [] : [];
        var added = asked.Contains(PlacedCriteria.PieceOverGround) ? space.Rules?.Where(rule => rule.Model is not null).GroupBy(rule => rule.Name) ?? [] : [];
        return
        [
            .. All.Where(asked.Contains).SelectMany(criterion => OnceAProp(Criteria.Judge.Ask(space, criterion).Where(judgement => !Aloft(space, judgement)).SelectMany(judgement => Lifting(space, judgement)))),
            .. own.GroupBy(line => line.Name).SelectMany(named => OnceAProp(named.SelectMany(line =>
                Criteria.Judge.Ask(space, PlacedCriteria.OfLine(line.Name, line.Piece.Kind, line.Against, line.Least, line.Declines), line.Piece)))),
            .. losses.GroupBy(line => line.Name).SelectMany(named => OnceAProp(named.SelectMany(line =>
                Criteria.Judge.Ask(space, LossCriteria.OfLine(line.Name, line.Piece.Kind, line.Part, line.ToGround, line.Most, line.Declines))
                    .Where(judgement => judgement.Subject.Piece == line.Piece)))),
            .. added.SelectMany(named => OnceAProp(named.SelectMany(rule => Criteria.Judge.Ask(space, Own(rule))
                .Where(judgement => ReferenceEquals(named.LastOrDefault(line => line.Covers(space.Record, judgement.Subject.Piece)), rule))))),
        ];
    }

    private static Criterion Own(StatedRule rule)
    {
        var model = All.First(criterion => criterion.Name == rule.Model);
        var limit = model.Limits[0];
        return model with
        {
            Name = rule.Name, Asks = $"Own rule, read as '{model.Name}' reads.", Alias = null, Fix = null,
            Subject = model.Subject.Kind switch
            {
                SubjectKind.Map => model.Subject with { Only = rule.Only, Without = rule.Without },
                SubjectKind.Piece => model.Subject with { Without = rule.Without },
                _ => model.Subject,
            },
            Ways = rule.Ways ?? model.Ways,
            Against = rule.Against ?? model.Against, ByKind = rule.Against is null ? model.ByKind : null,
            Limits = [limit with { Name = rule.Name, Low = rule.Least, High = rule.Most }],
        };
    }

    /// <summary>Every criterion <paramref name="piece"/> fails on a build that holds it, of all or those <paramref name="among"/>, in their order.</summary>
    public static IEnumerable<Judgement> AtPlacement(Space space, Piece piece, IReadOnlyList<Criterion>? among = null) =>
        OfPlacement(space, piece, among)
            .SelectMany(criterion => Criteria.Judge.Ask(space, criterion, piece.Id)).Where(judgement => !judgement.Met);

    /// <summary>The criteria asked of <paramref name="piece"/> when it is placed.</summary>
    internal static IEnumerable<Criterion> OfPlacement(Space space, Piece piece, IReadOnlyList<Criterion>? among = null) =>
        (among ?? All).Where(criterion => !OverEveryPiece(criterion) && criterion.Subject is { Kind: SubjectKind.Piece } asked && (asked.Word is not null || asked.Only is not null) && asked.Names(space.Record, piece.Id, asked.Part));

    private static bool Aloft(Space space, Judgement judgement) =>
        judgement.Criterion.Name == PlacedCriteria.PieceOverGround.Name && judgement.Subject.Piece is { } piece && space.Layout?.Aloft?.Contains(piece) == true;

    private static IEnumerable<Judgement> Lifting(Space space, Judgement judgement) =>
        judgement.Subject.Piece is not { } piece || space.Layout?.Lifted?.Contains((piece, judgement.Criterion.Name)) != true ? [judgement]
        : judgement.Met ? [] : [judgement with { LiftedBy = judgement.Criterion.Name }];

    private static IEnumerable<Judgement> OnceAProp(IEnumerable<Judgement> judgements) =>
        judgements.GroupBy(judgement => judgement.Piece)
            .SelectMany(images => images.Key is null ? images : images.OrderBy(judgement => judgement.Met).Take(1));

    /// <summary>What a criterion reads, itself or through its named relation, or null for a statement.</summary>
    public static MeasureAsked? Measure(Criterion criterion) =>
        criterion.Reads ?? MeasureCatalogue.Named.FirstOrDefault(relation => relation.Name == criterion.Relation)?.Reads;

    private static bool OverEveryPiece(Criterion criterion) =>
        new[] { Measure(criterion), criterion.Over?.Reads }.Any(asked => MeasureCatalogue.Row(asked) is { EveryPiece: true });
}
