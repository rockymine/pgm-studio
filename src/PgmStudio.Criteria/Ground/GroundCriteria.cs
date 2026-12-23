using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that shaped ground joins the land around it: no long lip and no long flat face.</summary>
public static class GroundCriteria
{
    /// <summary>No lip runs along <see cref="LongestLip"/> columns or more.</summary>
    public static readonly Criterion GroundJoinsWithoutLip = Criterion.Complaint("ground joins without lip", CriteriaGroups.Ground,
        "No lip runs along LongestLip columns or more.", Subject.Map, new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Count, MeasuredPlaces.Lip), Limit.Most(nameof(LongestLip), LongestLip, MeasureUnit.Columns));

    /// <summary>No flat face runs along <see cref="LongestFlatFace"/> columns or more.</summary>
    public static readonly Criterion FlatJoinsLand = Criterion.Complaint("flat joins land", CriteriaGroups.Ground,
        "No flat face runs along LongestFlatFace columns or more.", Subject.Map, new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Count, MeasuredPlaces.FlatFace), Limit.Most(nameof(LongestFlatFace), LongestFlatFace, MeasureUnit.Columns));

    /// <summary>The most columns a lip may run along.</summary>
    public const int LongestLip = 5;

    /// <summary>The most columns a flat face may run along.</summary>
    public const int LongestFlatFace = 7;

    /// <summary>Every ground criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [GroundJoinsWithoutLip, FlatJoinsLand];
}
