using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criterion every chest of the built world is judged by against what it holds.</summary>
public static class ChestCriteria
{
    /// <summary>Every chest holds at least one item stack.</summary>
    public static readonly Criterion ChestFilled = Criterion.Complaint("chest filled", CriteriaGroups.Pieces,
        "Every chest holds at least one item stack.", Subject.Map, new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Chest), Limit.Least("stacks", 1, MeasureUnit.Count, "stacks"));

    /// <summary>Every chest criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [ChestFilled];
}
