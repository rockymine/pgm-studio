using PgmStudio.Vocabulary;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a laid path lies level across its line and is walked along it without a jump or a fall.</summary>
public static class PathCriteria
{
    /// <summary>The ground on either side of a path's line lies within <see cref="Tilt"/> blocks of each other.</summary>
    public static readonly Criterion PathLevelAcross = Criterion.Complaint("path level across", CriteriaGroups.Ground,
        "The ground on either side of a path's line lies within Tilt blocks of each other.", Subject.Each(PieceKinds.Stroke), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Across, MeasureValue.Greatest), Limit.Most(nameof(Tilt), Tilt - 1, MeasureUnit.Blocks));

    /// <summary>Each block of a path is at most one step up or down from the one before.</summary>
    public static readonly Criterion PathWalkedAlong = Criterion.Complaint("path walked along", CriteriaGroups.Ground,
        "Each block of a path is at most one step up or down from the one before.", Subject.Each(PieceKinds.Stroke), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Along, MeasureValue.Greatest),
        Limit.Most(nameof(Step.MaxWalk), Step.MaxWalk, MeasureUnit.Blocks));

    /// <summary>A path lays at most <see cref="Overlaid"/> blocks over blocks a built piece laid.</summary>
    public static readonly Criterion PathOverNothingBuilt = Criterion.Complaint("path over nothing built", CriteriaGroups.Ground,
        "A path lays at most Overlaid blocks over blocks a built piece laid.", Subject.Each(PieceKinds.Stroke), new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.LaidOver), Limit.Most(nameof(Overlaid), Overlaid, MeasureUnit.Count, "blocks"));

    /// <summary>A stroke lays no column inside the outer ring of a building's footprint.</summary>
    public static readonly Criterion StrokeOutsideBuildings = Criterion.Complaint("stroke outside buildings", CriteriaGroups.Ground,
        "A stroke lays no column inside the outer ring of a building's footprint.", Subject.Each(PieceKinds.Stroke), new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.InsideWalls),
        Limit.Most("columns inside", 0, MeasureUnit.Columns)) with { Against = PieceKinds.House };

    /// <summary>A road ends where a player goes.</summary>
    public static readonly Criterion RoadEndsAtPlace = Criterion.Complaint("road ends at place", CriteriaGroups.Ground,
        "A road ends within PlaceReach blocks of an objective, a house, the door of a stated recipe, a cave mouth, another road or the void.",
        Subject.Each(PieceKinds.Stroke), new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Greatest, MeasuredPlaces.LineEnds),
        Limit.Most(nameof(PlaceReach), PlaceReach, MeasureUnit.Blocks)) with
    {
        Against = Other.AnyOf([.. PieceKinds.Objectives.Prepend(PieceKinds.House).Select(kind => Subject.Each(kind)), Subject.Each(PieceKinds.Object, StampParts.Door)]),
        Alias = DressingRules.RoadEnd,
    };

    /// <summary>How far from a place the end of a road may lie.</summary>
    public const int PlaceReach = 3;

    /// <summary>How many blocks of a built piece a path may lay over.</summary>
    public const int Overlaid = 0;

    /// <summary>The height difference across a path at which it tilts.</summary>
    public const int Tilt = 4;

    /// <summary>Every path criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [PathLevelAcross, PathWalkedAlong, PathOverNothingBuilt, StrokeOutsideBuildings, RoadEndsAtPlace];
}
