using PgmStudio.Measures;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria a tree is asked before it is laid and again on the finished map.</summary>
public static class TreeCriteria
{
    /// <summary>The fewest blocks from a tree's foot to a goal's structure.</summary>
    public const int GoalLeast = 5;

    /// <summary>The fewest blocks from a tree's foot to a goal's marker.</summary>
    public const int GoalMarkerLeast = 10;

    /// <summary>The fewest blocks from a tree's foot to what the map is played with.</summary>
    public const int KeptClearLeast = 3;

    /// <summary>The fewest blocks from a tree's foot to a road.</summary>
    public const int RoadLeast = 3;

    /// <summary>The fewest blocks from a tree's foot to a house.</summary>
    public const int HouseLeast = 2;

    /// <summary>The fewest columns between two things that may not share one.</summary>
    public const int ApartLeast = 1;

    /// <summary>The least share of the ground round a tree's foot a tree roots in.</summary>
    public const double SoilLeast = 0.5;

    /// <summary>A tree stands clear of a goal's structure.</summary>
    public static readonly Criterion TreeOffGoal = Off("tree off goal", "A tree's foot keeps the limit from a goal's structure.",
        PlayRegions.Goal, nameof(GoalLeast), GoalLeast, ObjectiveRules.PropInClearance);

    /// <summary>A tree stands clear of a goal's marker.</summary>
    public static readonly Criterion TreeOffGoalMarker = Off("tree off goal marker", "A tree's foot keeps the limit from a goal's marker.",
        PlayRegions.GoalMarker, nameof(GoalMarkerLeast), GoalMarkerLeast, ObjectiveRules.PropInClearance);

    /// <summary>A tree stands clear of a spawn and its protection.</summary>
    public static readonly Criterion TreeOffSpawnGround = Off("tree off spawn ground", "A tree's foot keeps the limit from a spawn and its protection.",
        PlayRegions.SpawnGround, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A tree stands clear of a wool, its protection and its monuments.</summary>
    public static readonly Criterion TreeOffWoolGround = Off("tree off wool ground",
        "A tree's foot keeps the limit from a wool, its protection and its monuments.",
        PlayRegions.WoolGround, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A tree stands outside the lane in front of a door.</summary>
    public static readonly Criterion TreeOffDoorApproach = Off("tree off door approach", "A tree's foot stands outside the lane in front of a room's door.",
        PlayRegions.DoorApproach, nameof(ApartLeast), ApartLeast, DressingRules.KeptClear);

    /// <summary>A tree stands outside a shape marked as kept clear.</summary>
    public static readonly Criterion TreeOffKeptClear = Off("tree off kept clear", "A tree's foot stands outside every shape marked as kept clear.",
        PlayRegions.KeptClear, nameof(ApartLeast), ApartLeast, DressingRules.KeptClear);

    /// <summary>A tree stands clear of the rooms, walls and goals.</summary>
    public static readonly Criterion TreeOffGamePieces = Off("tree off game pieces", "A tree's foot keeps the limit from every piece the match is played with.",
        BuildStages.GamePieces, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A tree stands clear of an item spawner's pad.</summary>
    public static readonly Criterion TreeOffSpawner = Off("tree off spawner", "A tree's foot keeps the limit from an item spawner's pad.",
        PieceKinds.Spawner, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A tree stands clear of an enclosure's blocks over the ground.</summary>
    public static readonly Criterion TreeOffEnclosure = Off("tree off enclosure", "A tree's foot keeps the limit from an enclosure's open blocks.",
        PieceKinds.Enclosure, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A tree stands clear of a schematic.</summary>
    public static readonly Criterion TreeOffSchematic = Off("tree off schematic", "A tree's foot keeps the limit from a schematic.",
        PieceKinds.Schematic, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A tree stands in no water or lava.</summary>
    public static readonly Criterion TreeOffFluid = Off("tree off fluid", "A tree's foot stands in no column of a fluid.",
        PieceKinds.Fluid, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A tree stands outside every house.</summary>
    public static readonly Criterion TreeOutsideHouse = Off("tree outside house", "A tree's foot stands in no column of a house.",
        PieceKinds.House, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A tree stands on no boulder.</summary>
    public static readonly Criterion TreeOffBoulder = Off("tree off boulder", "A tree's foot stands in no column of a boulder.",
        PieceKinds.Boulder, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A tree stands on no chest.</summary>
    public static readonly Criterion TreeOffChest = Off("tree off chest", "A tree's foot stands in no column of a chest.",
        PieceKinds.Chest, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A tree stands on no road.</summary>
    public static readonly Criterion TreeOffPaving = Off("tree off paving", "A tree's foot stands in no column of a road.",
        StampParts.Paving, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A tree stands back from a road.</summary>
    public static readonly Criterion TreeBackFromRoad = Off("tree back from road", "A tree's foot keeps the limit from a road.",
        StampParts.Paving, nameof(RoadLeast), RoadLeast, DressingRules.RoadStandoff);

    /// <summary>A tree stands back from a house.</summary>
    public static readonly Criterion TreeBackFromHouse = Off("tree back from house", "A tree's foot keeps the limit from a house.",
        PieceKinds.House, nameof(HouseLeast), HouseLeast, DressingRules.KeptClear);

    /// <summary>A tree shares no block and no block face with another tree.</summary>
    public static readonly Criterion TreesApart = new("trees apart", CriteriaGroups.Pieces, "A tree shares no block and no block face with another tree.",
        Subject.Each(PieceKinds.Tree), null, Severity.Decline, [], Against: PieceKinds.Tree, Relation: "sharesNoFace", Alias: DressingRules.TreesTouch);

    /// <summary>A tree stands among soil.</summary>
    public static readonly Criterion TreeOnSoil = Criterion.Complaint("tree on soil", CriteriaGroups.Pieces,
        "The ground round a tree's foot is soil for at least the limit, where a rim of another block does not count.", Subject.Each(PieceKinds.Tree, StampParts.Foot),
        new MeasureAsked(MeasureName.Cover, MeasureWay.Neighbours, MeasureValue.Ratio), Limit.Least(nameof(SoilLeast), SoilLeast, MeasureUnit.Share))
        with { Against = BlockGroups.RootingSoil, Alias = DressingRules.TreeOnBareGround };

    private static readonly IReadOnlyList<Criterion> Distances =
    [
        TreeOffGoal, TreeOffGoalMarker, TreeOffSpawnGround, TreeOffWoolGround, TreeOffDoorApproach, TreeOffKeptClear, TreeOffGamePieces,
        TreeOffSpawner, TreeOffEnclosure, TreeOffSchematic, TreeOffFluid, TreeOutsideHouse, TreeOffBoulder, TreeOffChest, TreeOffPaving,
        TreeBackFromRoad, TreeBackFromHouse,
    ];

    /// <summary>Every tree criterion, in the order they are asked.</summary>
    public static readonly IReadOnlyList<Criterion> All = [.. Distances, TreesApart, TreeOnSoil];

    private static Criterion Off(string name, string asks, string against, string limit, int least, string alias) =>
        new(name, CriteriaGroups.Pieces, asks, Subject.Each(PieceKinds.Tree, StampParts.Foot), new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least), Severity.Decline,
            [Limit.Least(limit, least, MeasureUnit.Blocks)], Against: against, Alias: alias);
}
