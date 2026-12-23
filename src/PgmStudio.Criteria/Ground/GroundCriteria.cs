using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that shaped ground joins the land around it, and that the bottom of the world matches the ground over it.</summary>
public static class GroundCriteria
{
    /// <summary>No lip runs along <see cref="LongestLip"/> columns or more.</summary>
    public static readonly Criterion GroundJoinsWithoutLip = Criterion.Complaint("ground joins without lip", CriteriaGroups.Ground,
        "No lip runs along LongestLip columns or more.", Subject.Map, new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Count, MeasuredPlaces.Lip), Limit.Most(nameof(LongestLip), LongestLip, MeasureUnit.Columns));

    /// <summary>No flat face runs along <see cref="LongestFlatFace"/> columns or more.</summary>
    public static readonly Criterion FlatJoinsLand = Criterion.Complaint("flat joins land", CriteriaGroups.Ground,
        "No flat face runs along LongestFlatFace columns or more.", Subject.Map, new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Count, MeasuredPlaces.FlatFace), Limit.Most(nameof(LongestFlatFace), LongestFlatFace, MeasureUnit.Columns));

    /// <summary>Ground lies over every column of bedrock at the bottom of the world.</summary>
    public static readonly Criterion BedrockUnderGround = Criterion.Complaint("bedrock under ground", CriteriaGroups.Ground,
        "A column with bedrock at y 0 holds another block over it, save in an approach wall.", Subject.Map with { Without = [PieceKinds.Wall] },
        new MeasureAsked(MeasureName.Cover, MeasureWay.Upwards, MeasureValue.Count, MeasuredPlaces.Void), Limit.Most("bare columns", 0, MeasureUnit.Columns)) with { Alias = EditZoneRules.BedrockUnderVoid };

    /// <summary>Ground over the void has a block at the bottom of the world under it.</summary>
    public static readonly Criterion GroundMarkedOverVoid = Criterion.Complaint("ground marked over void", CriteriaGroups.Ground,
        "Every column of ground has a block at y 0, save under the roof of an enclosure.", Subject.Map,
        new MeasureAsked(MeasureName.Cover, MeasureWay.Underneath, MeasureValue.Count, MeasuredPlaces.Void), Limit.Most("unmarked columns", 0, MeasureUnit.Columns)) with { Alias = EditZoneRules.UnmarkedIsland };

    /// <summary>The most columns a lip may run along.</summary>
    public const int LongestLip = 5;

    /// <summary>The most columns a flat face may run along.</summary>
    public const int LongestFlatFace = 7;

    /// <summary>Every ground criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [GroundJoinsWithoutLip, FlatJoinsLand, BedrockUnderGround, GroundMarkedOverVoid];
}
