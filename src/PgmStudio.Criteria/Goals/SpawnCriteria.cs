using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a team walks out of its spawn and that nothing is built into its spawn point.</summary>
public static class SpawnCriteria
{
    /// <summary>From each spawn point a player walks past every spawn room placing no block.</summary>
    public static readonly Criterion SpawnWalksOut = Criterion.Complaint("spawn walks out", CriteriaGroups.Goals,
        "From each spawn point a player walks past every spawn room placing no block.", Subject.Each(PieceKinds.Spawn), "walksOut");

    /// <summary>No thing owns a block in the two courses a player spawns into.</summary>
    public static readonly Criterion SpawnPointClear = Criterion.Complaint("spawn point clear", CriteriaGroups.Goals,
        "No thing owns a block in the two courses a player spawns into.", Subject.Each(PieceKinds.Spawn), "pointClear");

    /// <summary>A player spawns facing within <see cref="Facing"/> degrees of a nearest way out of the spawn rooms.</summary>
    public static readonly Criterion SpawnFacesWayOut = Criterion.Complaint("spawn faces way out", CriteriaGroups.Goals,
        "A player spawns facing within Facing degrees of a nearest way out of the spawn rooms.", Subject.Each(PieceKinds.Spawn), new MeasureAsked(MeasureName.Sight, MeasureWay.Ahead, MeasureValue.Least, MeasuredPlaces.WayOut),
        Limit.Most(nameof(Facing), Facing, MeasureUnit.Degrees));

    /// <summary>The void ahead of every spawn door starts at least <see cref="DoorToVoid"/> blocks from it.</summary>
    public static readonly Criterion SpawnDoorOffVoid = Criterion.Complaint("spawn door off void", CriteriaGroups.Goals,
        "The void ahead of every door of a spawn starts at least 8 blocks from it.", Subject.Each(PieceKinds.Spawn), new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least, MeasuredPlaces.VoidAhead),
        Limit.Least(nameof(DoorToVoid), DoorToVoid, MeasureUnit.Blocks)) with { Alias = LayoutRules.SpawnDoorGround };

    /// <summary>The fewest blocks from a spawn's door to void ahead of it.</summary>
    public const int DoorToVoid = 8;

    /// <summary>How far, in degrees, a spawn's yaw may turn from its way out.</summary>
    public const double Facing = 45;

    /// <summary>Every spawn criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [SpawnWalksOut, SpawnPointClear, SpawnFacesWayOut, SpawnDoorOffVoid];
}
