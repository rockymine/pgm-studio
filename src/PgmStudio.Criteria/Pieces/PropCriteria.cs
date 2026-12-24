using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria a prop on the ground is asked before it is laid and again on the finished map.</summary>
/// <remarks>The house among the kinds is a stated recipe labelled one; a building has no part named foot.</remarks>
public static class PropCriteria
{
    /// <summary>The fewest blocks from a prop's foot to a goal's structure.</summary>
    public const int GoalLeast = 5;

    /// <summary>The fewest blocks from a prop's foot to a goal's marker.</summary>
    public const int GoalMarkerLeast = 10;

    /// <summary>The fewest blocks from a prop's foot to what the map is played with.</summary>
    public const int KeptClearLeast = 3;

    /// <summary>The fewest blocks from a tree's or object's foot to a road.</summary>
    public const int RoadLeast = 3;

    /// <summary>The fewest blocks from a prop's foot to a house.</summary>
    public const int HouseLeast = 2;

    /// <summary>The fewest columns between two pieces that may not share one.</summary>
    public const int ApartLeast = 1;

    private static readonly string[] Standing = [PieceKinds.Tree, PieceKinds.Boulder, PieceKinds.Object, PieceKinds.Chest, PieceKinds.House];
    private static readonly string[] NoTree = [PieceKinds.Boulder, PieceKinds.Object, PieceKinds.Chest, PieceKinds.House];
    private static readonly string[] Dry = [PieceKinds.Tree, PieceKinds.Object, PieceKinds.Chest, PieceKinds.House];

    /// <summary>A prop stands on ground with every column of its foot.</summary>
    public static readonly Criterion PropOverGround = Under("prop over ground", "Every column of a prop's foot has ground under it.",
        Standing, MeasuredPlaces.Floor, "columns without ground", null, DressingRules.NoGround);

    /// <summary>A prop stands clear of a goal's structure.</summary>
    public static readonly Criterion PropOffGoal = Off("prop off goal", "A prop's foot keeps the limit from a goal's structure.",
        Standing, PlayRegions.Goal, nameof(GoalLeast), GoalLeast, ObjectiveRules.PropInClearance);

    /// <summary>A prop stands clear of a goal's marker.</summary>
    public static readonly Criterion PropOffGoalMarker = Off("prop off goal marker", "A prop's foot keeps the limit from a goal's marker.",
        Standing, PlayRegions.GoalMarker, nameof(GoalMarkerLeast), GoalMarkerLeast, ObjectiveRules.PropInClearance);

    /// <summary>A prop stands clear of a spawn and its protection.</summary>
    public static readonly Criterion PropOffSpawnGround = Off("prop off spawn ground", "A prop's foot keeps the limit from a spawn and its protection.",
        Standing, PlayRegions.SpawnGround, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A prop stands clear of a wool, its protection and its monuments.</summary>
    public static readonly Criterion PropOffWoolGround = Off("prop off wool ground", "A prop's foot keeps the limit from a wool, its protection and its monuments.",
        Standing, PlayRegions.WoolGround, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A prop stands outside the lane in front of a door.</summary>
    public static readonly Criterion PropOffDoorApproach = Off("prop off door approach", "A prop's foot stands outside the lane in front of a room's door.",
        Standing, PlayRegions.DoorApproach, nameof(ApartLeast), ApartLeast, DressingRules.KeptClear);

    /// <summary>A prop stands outside a shape marked as kept clear.</summary>
    public static readonly Criterion PropOffKeptClear = Off("prop off kept clear", "A prop's foot stands outside every shape marked as kept clear.",
        Standing, PlayRegions.KeptClear, nameof(ApartLeast), ApartLeast, DressingRules.KeptClear);

    /// <summary>A prop stands clear of the rooms, walls and goals.</summary>
    public static readonly Criterion PropOffGamePieces = Off("prop off game pieces", "A prop's foot keeps the limit from every piece the match is played with.",
        Standing, BuildStages.GamePieces, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A prop stands clear of an item spawner's pad.</summary>
    public static readonly Criterion PropOffSpawner = Off("prop off spawner", "A prop's foot keeps the limit from an item spawner's pad.",
        Standing, PieceKinds.Spawner, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A prop stands clear of an enclosure's blocks over the ground.</summary>
    public static readonly Criterion PropOffEnclosure = Off("prop off enclosure", "A prop's foot keeps the limit from an enclosure's open blocks.",
        Standing, PieceKinds.Enclosure, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>Every prop but a tree stands clear of a drawn object.</summary>
    public static readonly Criterion PropOffDrawnObject = Off("prop off drawn object", "The foot of every prop but a tree keeps the limit from a drawn object.",
        NoTree, PlayRegions.DrawnObject, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A tree stands clear of an object, drawn or placed.</summary>
    public static readonly Criterion TreeOffObject = Off("tree off object", "A tree's foot keeps the limit from an object.",
        [PieceKinds.Tree], PieceKinds.Object, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>Every prop but a tree stands on no other object.</summary>
    public static readonly Criterion PropOffObject = Off("prop off object", "The foot of every prop but a tree stands in no column of another object.",
        NoTree, PieceKinds.Object, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A prop that is no boulder stands in no water or lava.</summary>
    public static readonly Criterion PropOffFluid = Off("prop off fluid", "The foot of a prop that is no boulder stands in no column of a fluid.",
        Dry, PieceKinds.Fluid, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A prop stands outside every house.</summary>
    public static readonly Criterion PropOutsideHouse = Off("prop outside house", "A prop's foot stands in no column of a house.",
        Standing, PieceKinds.House, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A prop stands on no other boulder.</summary>
    public static readonly Criterion PropOffBoulder = Off("prop off boulder", "A prop's foot stands in no column of another boulder.",
        Standing, PieceKinds.Boulder, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A prop stands on no other chest.</summary>
    public static readonly Criterion PropOffChest = Off("prop off chest", "A prop's foot stands in no column of another chest.",
        Standing, PieceKinds.Chest, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>An object or house stands in no tree.</summary>
    public static readonly Criterion PropOffTree = Off("prop off tree", "The foot of an object or house stands in no column of a tree.",
        [PieceKinds.Object, PieceKinds.House], PieceKinds.Tree, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A tree, object or chest stands on no road.</summary>
    public static readonly Criterion PropOffPaving = Off("prop off paving", "The foot of a tree, object or chest stands in no column of a road.",
        [PieceKinds.Tree, PieceKinds.Object, PieceKinds.Chest], StampParts.Paving, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A tree or object stands back from a road.</summary>
    public static readonly Criterion PropBackFromRoad = Off("prop back from road", "The foot of a tree or object keeps the limit from a road.",
        [PieceKinds.Tree, PieceKinds.Object], StampParts.Paving, nameof(RoadLeast), RoadLeast, DressingRules.RoadStandoff);

    /// <summary>A prop stands back from a house.</summary>
    public static readonly Criterion PropBackFromHouse = Off("prop back from house", "A prop's foot keeps the limit from a house.",
        Standing, PieceKinds.House, nameof(HouseLeast), HouseLeast, DressingRules.KeptClear);

    /// <summary>A boulder rests on a road with the outer ring of its foot alone.</summary>
    public static readonly Criterion BoulderOverRoadEdge = Under("boulder over road edge", "A boulder rests on a road with the outer ring of its foot alone.",
        [PieceKinds.Boulder], MeasuredPlaces.InsideWalls, "columns past the outer ring", StampParts.Paving, DressingRules.RoadStandoff);

    /// <summary>Every one of them, in the order they are asked.</summary>
    public static readonly IReadOnlyList<Criterion> All =
    [
        PropOverGround, PropOffGoal, PropOffGoalMarker, PropOffSpawnGround, PropOffWoolGround, PropOffDoorApproach, PropOffKeptClear, PropOffGamePieces, PropOffSpawner, PropOffEnclosure, PropOffDrawnObject, TreeOffObject, PropOffObject, PropOffFluid, PropOutsideHouse, PropOffBoulder, PropOffChest, PropOffTree, PropOffPaving, PropBackFromRoad, PropBackFromHouse, BoulderOverRoadEdge,
    ];

    private static Criterion Off(string name, string asks, IReadOnlyList<string> kinds, string against, string limit, int least, string alias) =>
        new(name, CriteriaGroups.Pieces, asks, Subject.EachOf(kinds, StampParts.Foot), new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least), Severity.Decline,
            [Limit.Least(limit, least, MeasureUnit.Blocks)], Against: against, Alias: alias);

    private static Criterion Under(string name, string asks, IReadOnlyList<string> kinds, string found, string limit, Other? against, string alias) =>
        new(name, CriteriaGroups.Pieces, asks, Subject.EachOf(kinds, StampParts.Foot), new MeasureAsked(MeasureName.Cover, MeasureWay.Underneath, MeasureValue.Count, found), Severity.Decline,
            [Limit.Most(limit, 0, MeasureUnit.Columns)], Against: against, Alias: alias);
}
