using PgmStudio.Minecraft.Palette;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that shaped ground joins the land around it, and that the bottom of the world matches the ground over it.</summary>
public static class GroundCriteria
{
    /// <summary>No lip runs along <see cref="LongestLip"/> columns or more.</summary>
    public static readonly Criterion GroundJoinsWithoutLip = Criterion.Complaint("ground joins without lip", CriteriaGroups.Ground,
        "No lip runs along LongestLip columns or more.", Subject.Map, new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Count, MeasuredPlaces.Lip), Limit.Most(nameof(LongestLip), LongestLip, MeasureUnit.Columns)) with { Fix = "For example, add a ramp along the drop, so that the ground on one side leads into it." };

    /// <summary>No flat join runs along <see cref="LongestFlatJoin"/> columns or more.</summary>
    public static readonly Criterion FlatJoinsLand = Criterion.Complaint("flat joins land", CriteriaGroups.Ground,
        "No flat join runs along LongestFlatJoin columns or more.", Subject.Map, new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Count, MeasuredPlaces.FlatJoin), Limit.Most(nameof(LongestFlatJoin), LongestFlatJoin, MeasureUnit.Columns)) with { Fix = "For example, add a step or a slope between the flat ground and the ground above or below it." };

    /// <summary>Ground lies over every column of bedrock at the bottom of the world.</summary>
    public static readonly Criterion BedrockUnderGround = Criterion.Complaint("bedrock under ground", CriteriaGroups.Ground,
        "A column with bedrock at y 0 holds another block over it, save in an approach wall.", Subject.Map with { Without = [PieceKinds.Wall] },
        new MeasureAsked(MeasureName.Cover, MeasureWay.Upwards, MeasureValue.Count, MeasuredPlaces.Void), Limit.Most("bare columns", 0, MeasureUnit.Columns)) with { Alias = EditZoneRules.BedrockUnderVoid };

    /// <summary>Ground over the void has a block at the bottom of the world under it.</summary>
    public static readonly Criterion GroundMarkedOverVoid = Criterion.Complaint("ground marked over void", CriteriaGroups.Ground,
        "Every column of ground has a block at y 0, save under the roof of an enclosure.", Subject.Map,
        new MeasureAsked(MeasureName.Cover, MeasureWay.Underneath, MeasureValue.Count, MeasuredPlaces.Void), Limit.Most("unmarked columns", 0, MeasureUnit.Columns)) with { Alias = EditZoneRules.UnmarkedIsland };

    /// <summary>Natural ground does not stand higher on both sides of a stair.</summary>
    public static readonly Criterion StairCutIntoLand = Criterion.Complaint("stair cut into the land", CriteriaGroups.Ground,
        "Natural ground stands higher on both sides at most on the share CutSides of the sides of a climbing shape.", Subject.Map with { Only = [PieceKinds.Shape] },
        new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Ratio, MeasuredPlaces.LandBothSides), Limit.Most(nameof(CutSides), CutSides, MeasureUnit.Share)) with
        {
            Against = BlockGroups.NaturalGround,
            Fix = "A way that leads underground gets a retaining wall in its own material, and a way to a lower part of the map gets the land eased down with a road modifier. A canyon modifier suits a place where a gully fits.",
        };

    /// <summary>The largest share of its sides where land may stand higher on both sides of a stair.</summary>
    public const double CutSides = 0.15;

    /// <summary>The most columns a lip may run along.</summary>
    public const int LongestLip = 5;

    /// <summary>The most columns a flat join may run along.</summary>
    public const int LongestFlatJoin = 7;

    /// <summary>Every ground criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [GroundJoinsWithoutLip, FlatJoinsLand, BedrockUnderGround, GroundMarkedOverVoid, StairCutIntoLand];
}
