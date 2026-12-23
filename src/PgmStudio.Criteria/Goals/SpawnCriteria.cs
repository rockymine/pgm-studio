using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a team walks out of its spawn and that nothing is built into its spawn point.</summary>
public static class SpawnCriteria
{
    /// <summary>From each spawn point a player walks past every spawn room placing no block.</summary>
    public static readonly Criterion SpawnWalksOut = Criterion.Complaint("spawnWalksOut", CriteriaGroups.Goals,
        "From each spawn point a player walks past every spawn room placing no block.", Subject.Each(PieceKinds.Spawn), "walksOut");

    /// <summary>No thing owns a block in the two courses a player spawns into.</summary>
    public static readonly Criterion SpawnPointClear = Criterion.Complaint("spawnPointClear", CriteriaGroups.Goals,
        "No thing owns a block in the two courses a player spawns into.", Subject.Each(PieceKinds.Spawn), "pointClear");

    /// <summary>A player spawns facing within <see cref="Facing"/> degrees of a nearest way out of the spawn rooms.</summary>
    public static readonly Criterion SpawnFacesWayOut = Criterion.Complaint("spawnFacesWayOut", CriteriaGroups.Goals,
        "A player spawns facing within Facing degrees of a nearest way out of the spawn rooms.", Subject.Each(PieceKinds.Spawn), new MeasureAsked(MeasureName.Sight, MeasureWay.Ahead, MeasureValue.Least, MeasuredPlaces.WayOut),
        Limit.Most(nameof(Facing), Facing, MeasureUnit.Degrees));

    /// <summary>How far, in degrees, a spawn's yaw may turn from its way out.</summary>
    public const double Facing = 45;

    /// <summary>Every spawn criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [SpawnWalksOut, SpawnPointClear, SpawnFacesWayOut];
}
