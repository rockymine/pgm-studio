using PgmStudio.Vocabulary;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a laid path lies level across its line and is walked along it without a jump or a fall.</summary>
public static class PathCriteria
{
    private static readonly Subject Roads = Subject.Map with { Only = [PieceKinds.Stroke] };
    private static readonly MeasureAsked Withheld = new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Missing);

    /// <summary>The ground on either side of a path's line lies within <see cref="Tilt"/> blocks of each other.</summary>
    public static readonly Criterion PathLevelAcross = Criterion.Complaint("path level across", CriteriaGroups.Ground,
        "The ground on either side of a path's line lies within Tilt blocks of each other.", Subject.Each(PieceKinds.Stroke), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Across, MeasureValue.Greatest), Limit.Most(nameof(Tilt), Tilt - 1, MeasureUnit.Blocks));

    /// <summary>Each block of a path is at most one step up or down from the one before.</summary>
    public static readonly Criterion PathWalkedAlong = Criterion.Complaint("path walked along", CriteriaGroups.Ground,
        "Each block of a path is at most one step up or down from the one before.", Subject.Each(PieceKinds.Stroke), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Along, MeasureValue.Greatest),
        Limit.Most(nameof(Step.MaxWalk), Step.MaxWalk, MeasureUnit.Blocks));

    /// <summary>A path lays at most <see cref="Overlaid"/> blocks over a piece outside <see cref="PieceKinds.Paved"/>.</summary>
    public static readonly Criterion PathOverNothingBuilt = Criterion.Complaint("path over nothing built", CriteriaGroups.Ground,
        "A path lays at most Overlaid blocks over blocks of a piece that is neither ground, a bank nor a road.", Subject.Each(PieceKinds.Stroke), new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.LaidOver), Limit.Most(nameof(Overlaid), Overlaid, MeasureUnit.Count, "blocks"));

    /// <summary>No water or lava keeps a block of a road, unless something stands over it.</summary>
    public static readonly Criterion RoadStaysDry = Criterion.Complaint("road stays dry", CriteriaGroups.Ground,
        "No water or lava lies in the way of a road, unless a bridge stands over it.", Roads, Withheld,
        Limit.Most("blocks over a fluid", 0, MeasureUnit.Count, "blocks")) with
    {
        Against = PieceKinds.Fluid,
        Fix = "Either lead the points of the road round the water, or state a bridge over it as an object.",
    };

    /// <summary>What a road did not lay where another piece holds the place.</summary>
    public static readonly Criterion RoadLaidWhole = new("road laid whole", CriteriaGroups.Ground,
        "No floor, pad, house or object keeps a block of a road.", Roads, Withheld, null,
        [Limit.Most("blocks kept by a piece", 0, MeasureUnit.Count, "blocks")]) { Against = Other.AnyOf(PieceKinds.All.Except(PieceKinds.Paved)) };

    /// <summary>A stroke lays no column inside the outer ring of a building's footprint.</summary>
    public static readonly Criterion StrokeOutsideBuildings = Criterion.Complaint("stroke outside buildings", CriteriaGroups.Ground,
        "A stroke lays no column inside the outer ring of the footprint of a house that is no spawn or wool room.", Subject.Each(PieceKinds.Stroke), new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.InsideWalls),
        Limit.Most("columns inside", 0, MeasureUnit.Columns)) with { Against = Other.AnyOf(Subject.Each(PieceKinds.House) with { Without = PieceKinds.HouseUses }) };

    /// <summary>A road ends where a player goes.</summary>
    public static readonly Criterion RoadEndsAtPlace = Criterion.Complaint("road ends at place", CriteriaGroups.Ground,
        "A road meets an objective, a house, the door of a stated recipe, a cave mouth, another road or the void in a build region at both ends, with at least half its width.",
        Subject.Each(PieceKinds.Stroke), new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Greatest, MeasuredPlaces.Line),
        Limit.Most(nameof(ShortOfPlace), ShortOfPlace, MeasureUnit.Blocks)) with
    {
        Against = Other.AnyOf([.. PieceKinds.Objectives.Prepend(PieceKinds.House).Select(kind => Subject.Each(kind)), Subject.Each(PieceKinds.Object, StampParts.Door)]),
        Alias = DressingRules.RoadEnd,
    };

    /// <summary>How many blocks short of a place half the width of a road may end.</summary>
    public const int ShortOfPlace = 0;

    /// <summary>How many blocks of a piece that is neither ground, a bank nor a road a path may lay over.</summary>
    public const int Overlaid = 0;

    /// <summary>The height difference across a path at which it tilts.</summary>
    public const int Tilt = 4;

    /// <summary>Every path criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [PathLevelAcross, PathWalkedAlong, PathOverNothingBuilt, RoadStaysDry, RoadLaidWhole, StrokeOutsideBuildings, RoadEndsAtPlace];
}
