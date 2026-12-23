using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>How a monument or core is found: open sky near it, ground and attackers that see it, level ground round it, no thing over it.</summary>
public static class GoalSightCriteria
{
    /// <summary>A player walks from the goal to open sky within <see cref="SkyWalkMost"/> blocks (OB40).</summary>
    public static readonly Criterion GoalNearOpenSky = Criterion.Complaint("goal near open sky", CriteriaGroups.Goals,
        "A player walks from the goal to open sky within the limit.", Subject.Region(PlayRegions.Goal), new MeasureAsked(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Least, MeasuredPlaces.OpenSky), Limit.Most(nameof(SkyWalkMost), SkyWalkMost, MeasureUnit.Blocks)) with { Alias = ObjectiveRules.GoalBuried };

    /// <summary>At least <see cref="SeenFromLeast"/> of the ground within its reach sees the goal (OB41).</summary>
    public static readonly Criterion GoalSeenAround = Criterion.Complaint("goal seen around", CriteriaGroups.Goals,
        "At least the limit share of the ground within reach of the goal sees it.", Subject.Region(PlayRegions.Goal), new MeasureAsked(MeasureName.Sight, MeasureWay.Around, MeasureValue.Ratio), Limit.Least(nameof(SeenFromLeast), SeenFromLeast, MeasureUnit.Share)) with { Alias = ObjectiveRules.GoalHidden };

    /// <summary>Every attacking team sees the goal ahead within <see cref="SeenAheadBy"/> of its walk (OB42).</summary>
    public static readonly Criterion GoalFoundEarly = Criterion.Complaint("goal found early", CriteriaGroups.Goals,
        "Every attacking team sees the goal ahead within the limit share of its walk.", Subject.Region(PlayRegions.Goal), new MeasureAsked(MeasureName.Sight, MeasureWay.Ahead, MeasureValue.Ratio), Limit.Most(nameof(SeenAheadBy), SeenAheadBy, MeasureUnit.Share)) with { Against = new Other(PieceKinds.Spawn, Whose.Enemy), Alias = ObjectiveRules.GoalFoundLate };

    /// <summary>A goal raised <see cref="Lookout.RaisedFrom"/> blocks or more has <see cref="PlatformLeast"/> level columns round it (OB50).</summary>
    public static readonly Criterion GoalStandsLow = Criterion.Complaint("goal stands low", CriteriaGroups.Goals,
        "A goal raised over the ground round it has as many level columns beside it as the limit.", Subject.Region(PlayRegions.Goal), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Area, MeasureValue.Count), Limit.Least(nameof(PlatformLeast), PlatformLeast, MeasureUnit.Columns)) with { Alias = ObjectiveRules.GoalRaised };

    /// <summary>No house, schematic, tree, boulder, cloud, wall or room shell roofs the goal (OB51).</summary>
    public static readonly Criterion GoalUnderNoThing = Criterion.Complaint("goal under no thing", CriteriaGroups.Goals,
        "No house, schematic, tree, boulder, cloud, wall or room shell roofs the goal.", Subject.Region(PlayRegions.Goal), "underNoThing") with
    {
        Against = Other.AnyOf([PieceKinds.House, PieceKinds.Schematic, PieceKinds.Tree, PieceKinds.Boulder, PieceKinds.Cloud, PieceKinds.Wall, .. PieceKinds.Rooms]),
        Alias = ObjectiveRules.GoalUnderAThing,
    };

    /// <summary>The longest walk from a goal to open sky, in blocks.</summary>
    public const int SkyWalkMost = 20;

    /// <summary>The least share of the ground around a goal that sees it.</summary>
    public const double SeenFromLeast = 0.15;

    /// <summary>The latest share of an attacking walk by which the goal is first seen ahead.</summary>
    public const double SeenAheadBy = 0.6;

    /// <summary>The fewest columns of ground level with a raised goal's seat.</summary>
    public const int PlatformLeast = 40;

    /// <summary>Every goal sight criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [GoalNearOpenSky, GoalSeenAround, GoalFoundEarly, GoalStandsLow, GoalUnderNoThing];

    /// <summary>The same criteria asked of a wool room, its walk to open sky only outside an enclosure.</summary>
    public static readonly IReadOnlyList<Criterion> OfRooms =
    [
        GoalNearOpenSky with { Subject = Subject.Each(PieceKinds.WoolRoom) with { NotUnder = PieceKinds.Enclosure } },
        .. new[] { GoalSeenAround, GoalFoundEarly, GoalStandsLow }.Select(asked => asked with { Subject = Subject.Each(PieceKinds.WoolRoom) }),
    ];
}
