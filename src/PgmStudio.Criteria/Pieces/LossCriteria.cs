using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a prop keeps most of the blocks it laid when later pieces are built.</summary>
public static class LossCriteria
{
    /// <summary>The share of its blocks a prop may lose to other pieces.</summary>
    public const double PropLoss = 0.33;

    /// <summary>A tree, boulder, house, schematic or cloud loses at most the share <see cref="PropLoss"/> of its blocks to other pieces.</summary>
    public static readonly Criterion PropKeepsItsBlocks = Criterion.Complaint("prop keeps its blocks", CriteriaGroups.Pieces,
        "A tree, boulder, house, schematic or cloud loses at most the share PropLoss of its blocks to other pieces.", Subject.Map, new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.LostByAProp),
        Limit.Most(nameof(PropLoss), PropLoss, MeasureUnit.Share));

    /// <summary>A tree keeps a block of its foot.</summary>
    public static readonly Criterion TreeKeepsItsFoot = Criterion.Complaint("tree keeps its foot", CriteriaGroups.Pieces,
        "Other pieces leave a tree at least one block of its foot.", Subject.Map, new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.LostByAProp),
        Limit.Most("foot lost", 0.99, MeasureUnit.Share)) with { Against = StampParts.Foot };

    /// <summary>Every criterion on what props lost, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [PropKeepsItsBlocks, TreeKeepsItsFoot];
}
