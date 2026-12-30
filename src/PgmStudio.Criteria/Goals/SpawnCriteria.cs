using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a team walks out of its spawn and that nothing is built into its spawn point.</summary>
public static class SpawnCriteria
{
    /// <summary>From each spawn point a player walks past every spawn room placing no block.</summary>
    public static readonly Criterion SpawnWalksOut = Criterion.Complaint("spawn walks out", CriteriaGroups.Goals,
        "From each spawn point a player walks past every spawn room placing no block.", Subject.Each(PieceKinds.Spawn), "walksOut") with { Fix = "For example, add a stair from the spawn down or up to the land." };

    /// <summary>No piece owns a block in the two courses a player spawns into.</summary>
    public static readonly Criterion SpawnPointClear = Criterion.Complaint("spawn point clear", CriteriaGroups.Goals,
        "No piece owns a block in the two courses a player spawns into.", Subject.Each(PieceKinds.Spawn), "pointClear") with { Fix = "For example, move the piece off the spawn point." };

    /// <summary>A player spawns facing within <see cref="Facing"/> degrees of a nearest way out of the spawn rooms.</summary>
    public static readonly Criterion SpawnFacesWayOut = Criterion.Complaint("spawn faces way out", CriteriaGroups.Goals,
        "A player spawns facing within Facing degrees of a nearest way out of the spawn rooms.", Subject.Each(PieceKinds.Spawn), new MeasureAsked(MeasureName.Sight, MeasureWay.Ahead, MeasureValue.Least, MeasuredPlaces.WayOut),
        Limit.Most(nameof(Facing), Facing, MeasureUnit.Degrees)) with { Fix = "For example, set the spawn's `turn` toward the way out of the room." };

    /// <summary>The void ahead of every spawn door starts at least <see cref="DoorToVoid"/> blocks from it.</summary>
    public static readonly Criterion SpawnDoorOffVoid = Criterion.Complaint("spawn door off void", CriteriaGroups.Goals,
        "The void ahead of every door of a spawn starts at least 8 blocks from it.", Subject.Each(PieceKinds.Spawn), new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least, MeasuredPlaces.VoidAhead),
        Limit.Least(nameof(DoorToVoid), DoorToVoid, MeasureUnit.Blocks)) with { Alias = LayoutRules.SpawnDoorGround };

    /// <summary>A player stands at every starting point of a map without teams.</summary>
    public static readonly Criterion StartStoodAt = Criterion.Complaint("start stood at", CriteriaGroups.Goals,
        "A player stands on ground at every starting point, at the height it states.", Subject.Each(PieceKinds.Start), "stoodAt") with { Fix = "For example, move the starting point onto ground." };

    /// <summary>From every starting point a player walks to at least half of the others.</summary>
    public static readonly Criterion StartLeadsToOthers = Criterion.Complaint("start leads to others", CriteriaGroups.Goals,
        "From every starting point a player walks to at least half of the others, placing no block.", Subject.Each(PieceKinds.Start), "leadsToOthers") with { Fix = "For example, add a path on foot from the starting point to the others." };

    /// <summary>Two starting points of a map without teams are at least <see cref="StartApart"/> blocks apart.</summary>
    public static readonly Criterion StartApartFromStart = Criterion.Complaint("start apart from start", CriteriaGroups.Goals,
        "Two starting points are at least 12 blocks apart in a straight line through space.", Subject.Each(PieceKinds.Start),
        new MeasureAsked(MeasureName.Distance, MeasureWay.StraightLine, MeasureValue.Least, MeasuredPlaces.OtherStart),
        Limit.Least(nameof(StartApart), StartApart, MeasureUnit.Blocks)) with { Fix = $"For example, move one of the two starting points to at least {StartApart} blocks from the other." };

    /// <summary>The fewest blocks between two starting points.</summary>
    public const int StartApart = 12;

    /// <summary>The fewest blocks from a spawn's door to void ahead of it.</summary>
    public const int DoorToVoid = 8;

    /// <summary>How far, in degrees, a spawn's yaw may turn from its way out.</summary>
    public const double Facing = 45;

    /// <summary>Every spawn criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [SpawnWalksOut, SpawnPointClear, SpawnFacesWayOut, SpawnDoorOffVoid, StartStoodAt, StartLeadsToOthers, StartApartFromStart];
}
