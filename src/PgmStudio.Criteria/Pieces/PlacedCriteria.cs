using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria a piece on the ground, or a stated recipe labelled house, is asked by its foot.</summary>
public static class PlacedCriteria
{
    /// <summary>The fewest blocks from a piece's foot to a goal's structure.</summary>
    public const int GoalLeast = 5;

    /// <summary>The fewest blocks from a piece's foot to a goal's marker.</summary>
    public const int GoalMarkerLeast = 10;

    /// <summary>The fewest blocks from a piece's foot to what the map is played with.</summary>
    public const int KeptClearLeast = 3;

    /// <summary>The fewest blocks from a tree's or object's foot to a road.</summary>
    public const int RoadLeast = 3;

    /// <summary>The fewest blocks from a piece's foot to a house.</summary>
    public const int HouseLeast = 2;

    /// <summary>The fewest columns between two pieces that may not share one.</summary>
    public const int ApartLeast = 1;

    private static readonly string[] Standing = [PieceKinds.Tree, PieceKinds.Boulder, PieceKinds.Object, PieceKinds.Chest, PieceKinds.House];
    private static readonly string[] NoTree = [.. Standing.Except([PieceKinds.Tree])];
    private static readonly string[] Dry = [.. Standing.Except([PieceKinds.Boulder, PieceKinds.Object])];

    /// <summary>A piece stands on ground with every column of its foot.</summary>
    public static readonly Criterion PieceOverGround = Under("piece over ground", "Every column of a piece's foot has ground under it.",
        Standing, MeasuredPlaces.Floor, "columns without ground", null, DressingRules.NoGround);

    /// <summary>A piece stands clear of a goal's structure.</summary>
    public static readonly Criterion PieceOffGoal = Off("piece off goal", "A piece's foot keeps the limit from a goal's structure.",
        Standing, PlayRegions.Goal, nameof(GoalLeast), GoalLeast, ObjectiveRules.PieceInClearance)
        with { Subject = Subject.EachOf(Standing, StampParts.Foot) with { LaidToo = true }, ByKind = new Dictionary<string, Other> { [PieceKinds.House] = PlayRegions.GoalOutsideWalls } };

    /// <summary>A piece stands clear of a goal's marker.</summary>
    public static readonly Criterion PieceOffGoalMarker = Off("piece off goal marker", "A piece's foot keeps the limit from a goal's marker.",
        Standing, PlayRegions.GoalMarker, nameof(GoalMarkerLeast), GoalMarkerLeast, ObjectiveRules.PieceInClearance)
        with { Subject = Subject.EachOf(Standing, StampParts.Foot) with { LaidToo = true }, ByKind = new Dictionary<string, Other> { [PieceKinds.House] = PlayRegions.GoalMarkerOutsideWalls } };

    /// <summary>A piece stands clear of what the match is played with and on.</summary>
    public static readonly Criterion PieceKeepsClear = Off("piece keeps clear", "A piece's foot keeps the limit from what the match is played with and on.",
        Standing, Other.AnyOf([PlayRegions.SpawnGround, PlayRegions.WoolGround, BuildStages.GamePieces, PieceKinds.Spawner, PieceKinds.Enclosure]), nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A piece stands outside the lane in front of a door.</summary>
    public static readonly Criterion PieceOffDoorApproach = Off("piece off door approach", "A piece's foot stands outside the lane in front of a room's door.",
        Standing, PlayRegions.DoorApproach, nameof(ApartLeast), ApartLeast, DressingRules.KeptClear);

    /// <summary>A piece stands outside a shape marked as kept clear.</summary>
    public static readonly Criterion PieceOffKeptClear = Off("piece off kept clear", "A piece's foot stands outside every shape marked as kept clear.",
        Standing, PlayRegions.KeptClear, nameof(ApartLeast), ApartLeast, DressingRules.KeptClear);

    /// <summary>Every piece but a tree stands clear of a drawn object.</summary>
    public static readonly Criterion PieceOffDrawnObject = Off("piece off drawn object", "The foot of every piece but a tree keeps the limit from a drawn object.",
        NoTree, PlayRegions.DrawnObject, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A tree stands clear of an object, drawn or placed.</summary>
    public static readonly Criterion TreeOffObject = Off("tree off object", "A tree's foot keeps the limit from an object.",
        [PieceKinds.Tree], PieceKinds.Object, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>Every piece but a tree stands on no other object.</summary>
    public static readonly Criterion PieceOffObject = Off("piece off object", "The foot of every piece but a tree stands in no column of another object.",
        NoTree, PieceKinds.Object, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A tree, house or chest stands in no water or lava.</summary>
    public static readonly Criterion PieceOffFluid = Off("piece off fluid", "The foot of a tree, house or chest stands in no column of a fluid.",
        Dry, PieceKinds.Fluid, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A piece stands on no other boulder.</summary>
    public static readonly Criterion PieceOffBoulder = Off("piece off boulder", "A piece's foot stands in no column of another boulder.",
        Standing, PieceKinds.Boulder, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A piece stands on no other chest.</summary>
    public static readonly Criterion PieceOffChest = Off("piece off chest", "A piece's foot stands in no column of another chest.",
        Standing, PieceKinds.Chest, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>An object or house stands in no tree.</summary>
    public static readonly Criterion PieceOffTree = Off("piece off tree", "The foot of an object or house stands in no column of a tree.",
        [PieceKinds.Object, PieceKinds.House], PieceKinds.Tree, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A chest stands on no road.</summary>
    public static readonly Criterion PieceOffPaving = Off("piece off paving", "A chest's foot stands in no column of a road.",
        [PieceKinds.Chest], PieceKinds.Path, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken).NotOfABridge();

    /// <summary>A tree or object stands back from a road.</summary>
    public static readonly Criterion PieceBackFromRoad = Off("piece back from road", "The foot of a tree or object keeps the limit from a road.",
        [PieceKinds.Tree, PieceKinds.Object], PieceKinds.Path, nameof(RoadLeast), RoadLeast, DressingRules.RoadStandoff).NotOfABridge();

    /// <summary>A piece stands back from a house.</summary>
    public static readonly Criterion PieceBackFromHouse = Off("piece back from house", "A piece's foot keeps the limit from a house.",
        Standing, PieceKinds.House, nameof(HouseLeast), HouseLeast, DressingRules.KeptClear);

    /// <summary>Every one of them, in the order they are asked.</summary>
    public static readonly IReadOnlyList<Criterion> All =
    [
        PieceOverGround, PieceOffGoal, PieceOffGoalMarker, PieceKeepsClear, PieceOffDoorApproach, PieceOffKeptClear, PieceOffDrawnObject, TreeOffObject, PieceOffObject, PieceOffFluid, PieceOffBoulder, PieceOffChest, PieceOffTree, PieceOffPaving, PieceBackFromRoad, PieceBackFromHouse,
    ];

    /// <summary>Those a house is asked by the columns of its walls before it is laid.</summary>
    public static readonly IReadOnlyList<Criterion> OfHouseWalls = [PieceOverGround, PieceOffGoal, PieceOffGoalMarker, PieceOffDoorApproach];

    /// <summary>Those a house is asked by the columns of its walls and eaves before it is laid.</summary>
    public static readonly IReadOnlyList<Criterion> OfHouseEaves = [PieceOffFluid, PieceOffChest, PieceBackFromHouse];

    /// <summary>The row a map's own line of one distance makes.</summary>
    /// <param name="name">The line's id.</param>
    /// <param name="kind">The kind it is asked of.</param>
    /// <param name="against">What it is measured to.</param>
    /// <param name="least">The fewest blocks.</param>
    /// <param name="declines">True to refuse.</param>
    public static Criterion OfLine(string name, string kind, Other against, int least, bool declines = true)
    {
        var studio = All.FirstOrDefault(row => row.Name == name);
        return new Criterion(name, CriteriaGroups.Pieces, studio?.Asks ?? "A piece's foot keeps the limit of a line of the map.", Subject.EachOf([kind], StampParts.Foot),
            new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least), declines ? Severity.Decline : Severity.Complaint,
            [Limit.Least("within", least, MeasureUnit.Blocks)], Against: against, Alias: studio?.Alias ?? DressingRules.PlacementLine);
    }

    private static Criterion NotOfABridge(this Criterion criterion) => criterion with { Subject = criterion.Subject with { Without = [StatedRecipes.Bridge] } };

    private static Criterion Off(string name, string asks, IReadOnlyList<string> kinds, Other against, string limit, int least, string alias) =>
        new(name, CriteriaGroups.Pieces, asks, Subject.EachOf(kinds, StampParts.Foot), new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least), Severity.Decline,
            [Limit.Least(limit, least, MeasureUnit.Blocks)], Against: against, Alias: alias);

    private static Criterion Under(string name, string asks, IReadOnlyList<string> kinds, string found, string limit, Other? against, string alias) =>
        new(name, CriteriaGroups.Pieces, asks, Subject.EachOf(kinds, StampParts.Foot), new MeasureAsked(MeasureName.Cover, MeasureWay.Underneath, MeasureValue.Count, found), Severity.Decline,
            [Limit.Most(limit, 0, MeasureUnit.Columns)], Against: against, Alias: alias);
}
