using PgmStudio.Measures;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>Every criterion the studio judges a built map by, each stated once with what it reads and the limits it holds.</summary>
public static class CriteriaCatalogue
{
    private static readonly IReadOnlyList<(IReadOnlyList<Criterion> Asks, Func<Space, IReadOnlyList<Judgement>> Judge)> Classes =
    [
        (RecordCriteria.All, RecordCriteria.Judge), (BlockCriteria.All, BlockCriteria.Judge), (PieceCriteria.All, PieceCriteria.Judge),
        (HouseCriteria.All, HouseCriteria.Judge), (ObserverCriteria.All, ObserverCriteria.Judge),
        (EnclosureCriteria.All, EnclosureCriteria.Judge), (ChestCriteria.All, ChestCriteria.Judge),
        (SymmetryCriteria.All, SymmetryCriteria.Judge), (PathCriteria.All, PathCriteria.Judge), (WoolRoomCriteria.All, WoolRoomCriteria.Judge),
        (SpawnCriteria.All, SpawnCriteria.Judge), (WallCriteria.All, WallCriteria.Judge), (NeckCriteria.All, NeckCriteria.Judge),
        (GroundCriteria.All, GroundCriteria.Judge), (PlacementCriteria.All, PlacementCriteria.Judge), (TreeCriteria.All, TreeCriteria.Judge),
        (BuildZoneCriteria.All, BuildZoneCriteria.Judge), (StatementCriteria.All, StatementCriteria.Judge),
        (SpacingCriteria.All, SpacingCriteria.Judge), (AlignmentCriteria.All, AlignmentCriteria.Judge), (GoalSightCriteria.All, GoalSightCriteria.Judge),
    ];

    /// <summary>Every criterion, grouped as their classes list them.</summary>
    public static readonly IReadOnlyList<Criterion> All = [.. Classes.SelectMany(asked => asked.Asks)];

    /// <summary>Every judgement of the catalogue on <paramref name="space"/>.</summary>
    public static IReadOnlyList<Judgement> Judge(Space space) => Judge(space, All);

    /// <summary>The judgements of <paramref name="criteria"/>; one whose measure needs what the space lacks gives none.</summary>
    public static IReadOnlyList<Judgement> Judge(Space space, params IReadOnlyList<Criterion> criteria)
    {
        var asked = criteria.ToHashSet();
        return [.. Classes.Where(held => held.Asks.Any(asked.Contains)).SelectMany(held => held.Judge(space)).Where(judgement => asked.Contains(judgement.Criterion))];
    }

    /// <summary>Every criterion <paramref name="piece"/> fails on a build that holds it, in the order they are asked.</summary>
    public static IEnumerable<Judgement> AtPlacement(Space space, Piece piece) =>
        piece.Id.Kind == Vocabulary.PieceKinds.Tree ? TreeCriteria.Failing(space, piece) : [];

    /// <summary>The measure kind or named relation a criterion reads, or null where the catalogue holds no such name.</summary>
    public static string? Measure(Criterion criterion) =>
        criterion.Reads is not { } reads ? null
        : MeasureCatalogue.Named.FirstOrDefault(relation => relation.Name == reads) is { } relation ? $"{relation.Measure} {relation.Kind}"
        : MeasureCatalogue.All.Any(kind => $"{kind.Measure} {kind.Kind}" == reads) ? reads
        : null;
}
