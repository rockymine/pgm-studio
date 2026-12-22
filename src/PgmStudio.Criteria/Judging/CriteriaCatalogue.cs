using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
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
        .. SpawnCriteria.All, .. WallCriteria.All, .. NeckCriteria.All, .. GroundCriteria.All, .. PlacementCriteria.All, .. TreeCriteria.All,
        .. StatementCriteria.All, .. BuildZoneCriteria.All, .. SpacingCriteria.All, .. AlignmentCriteria.All, .. GoalSightCriteria.All,
    ];

    /// <summary>Every judgement of the catalogue on one built map, with the middle front read.</summary>
    /// <param name="standing">Where the pieces of the intent stand.</param>
    /// <param name="surface">The course each column's ground tops at.</param>
    /// <param name="onFoot">The ground walked.</param>
    /// <param name="laidTo">The symmetry the world was built to, or null.</param>
    /// <param name="regions">The columns of each <see cref="Vocabulary.PlayRegions"/> word, or null.</param>
    public static (IReadOnlyList<Judgement> Judgements, ZoneFront.Reading? Front) Judge(VoxelWorld world, WorldProvenance record, Standing standing,
        IReadOnlyDictionary<(int X, int Z), int> surface, WalkGround onFoot, Fold? laidTo,
        IReadOnlyDictionary<string, Columns>? regions = null)
    {
        var statements = ZoneStatements.Of(standing);
        var reached = OnFoot.Reached(statements.Spawns ?? [], onFoot);
        var walked = reached.Where(place => place.Value == 0).Select(place => place.Key).ToHashSet();
        var places = reached.Keys.ToHashSet();
        var (zones, front) = BuildZoneCriteria.Judge(world, record, statements, onFoot);
        return (
        [
            .. RecordCriteria.Judge(record),
            .. BlockCriteria.Judge(world, record),
            .. PieceCriteria.Judge(world, record),
            .. HouseCriteria.Judge(world, record, onFoot, places),
            .. ObserverCriteria.Judge(record),
            .. EnclosureCriteria.Judge(record),
            .. ChestCriteria.Judge(world),
            .. SymmetryCriteria.Judge(world, record, laidTo),
            .. PathCriteria.Judge(record),
            .. WoolRoomCriteria.Judge(world, record, statements.Floor, places, onFoot),
            .. SpawnCriteria.Judge(record, standing, onFoot),
            .. WallCriteria.Judge(record, onFoot),
            .. NeckCriteria.Judge(world, record, standing, statements.Zone, onFoot),
            .. GroundCriteria.Judge(surface, record),
            .. PlacementCriteria.Judge(record),
            .. TreeCriteria.Judge(new Space(record, world, Regions: regions)),
            .. PieceCriteria.Unreached(record, onFoot, walked),
            .. zones,
            .. StatementCriteria.Judge(standing.Intent),
            .. SpacingCriteria.Judge(world, record, standing, onFoot),
            .. AlignmentCriteria.Judge(record, standing.Intent),
            .. GoalSightCriteria.Judge(world, record, standing, onFoot),
        ], front);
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
