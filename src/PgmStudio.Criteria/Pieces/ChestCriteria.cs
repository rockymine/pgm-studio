using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria every chest is judged by: what it holds and what it stands on.</summary>
public static class ChestCriteria
{
    /// <summary>Every chest holds at least one item stack.</summary>
    public static readonly Criterion ChestFilled = Criterion.Complaint("chest filled", CriteriaGroups.Pieces,
        "Every chest holds at least one item stack.", Subject.Map, new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Chest), Limit.Least("stacks", 1, MeasureUnit.Count, "stacks"));

    /// <summary>A chest stands on a block.</summary>
    public static readonly Criterion ChestOnABlock = new("chest on a block", CriteriaGroups.Pieces, "A chest has a block right under it.", Subject.Each(PieceKinds.Chest),
        new MeasureAsked(MeasureName.Cover, MeasureWay.Underneath, MeasureValue.Least), Severity.Decline, [Limit.Most("air under it", 0, MeasureUnit.Blocks)], Alias: DressingRules.NoGround);

    /// <summary>Every chest criterion.</summary>
    public static readonly IReadOnlyList<Criterion> All = [ChestFilled, ChestOnABlock];
}
