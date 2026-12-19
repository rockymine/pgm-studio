using PgmStudio.Measures;

namespace PgmStudio.Criteria;

/// <summary>Every criterion the studio judges a built map by, each stated once with what it reads and the limits it holds.</summary>
public static class CriteriaCatalogue
{
    /// <summary>Every criterion, grouped as their classes list them.</summary>
    public static readonly IReadOnlyList<Criterion> All =
    [
        .. RecordCriteria.All, .. BlockCriteria.All, .. PieceCriteria.All, .. HouseCriteria.All, .. ObserverCriteria.All,
        .. EnclosureCriteria.All, .. ChestCriteria.All, .. SymmetryCriteria.All, .. PathCriteria.All, .. WoolRoomCriteria.All,
        .. SpawnCriteria.All, .. WallCriteria.All, .. NeckCriteria.All, .. GroundCriteria.All, .. PlacementCriteria.All,
        .. StatementCriteria.All, .. BuildZoneCriteria.All, .. SpacingCriteria.All, .. AlignmentCriteria.All, .. GoalSightCriteria.All,
    ];

    /// <summary>The measure kind or named relation a criterion reads, or null where the catalogue holds no such name.</summary>
    public static string? Measure(Criterion criterion) =>
        criterion.Reads is not { } reads ? null
        : MeasureCatalogue.Named.FirstOrDefault(relation => relation.Name == reads) is { } relation ? $"{relation.Measure} {relation.Kind}"
        : MeasureCatalogue.All.Any(kind => $"{kind.Measure} {kind.Kind}" == reads) ? reads
        : null;
}
