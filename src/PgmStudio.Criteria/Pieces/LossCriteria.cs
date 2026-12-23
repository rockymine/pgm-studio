using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a prop keeps most of the blocks it laid when later pieces are built.</summary>
public static class LossCriteria
{
    /// <summary>The share of its blocks a prop may lose to other pieces.</summary>
    public const double PropLoss = 0.33;

    /// <summary>A tree, boulder, house, schematic or cloud loses at most the share <see cref="PropLoss"/> of its blocks to other pieces.</summary>
    public static readonly Criterion PropKeepsItsBlocks = new("prop keeps its blocks", CriteriaGroups.Pieces,
        "A tree, boulder, house, schematic or cloud loses at most the share PropLoss of its blocks to other pieces.", Subject.Map with { Only = [PieceKinds.Tree, PieceKinds.Boulder, PieceKinds.House, PieceKinds.Schematic, PieceKinds.Cloud] },
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.LostByAProp),
        Severity.Decline, [Limit.Most(nameof(PropLoss), PropLoss, MeasureUnit.Share)]);

    /// <summary>A tree, boulder or schematic keeps a block of its foot.</summary>
    public static readonly Criterion TreeKeepsItsFoot = Criterion.Complaint("tree keeps its foot", CriteriaGroups.Pieces,
        "Other pieces leave a tree, boulder or schematic at least one block of its foot.", Subject.Map with { Only = [PieceKinds.Tree, PieceKinds.Boulder, PieceKinds.Schematic] },
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.LostByAProp),
        Limit.Most("foot lost", 0.99, MeasureUnit.Share)) with { Against = StampParts.Foot };

    /// <summary>The inside of a house or room holds no block of a piece that is not its own.</summary>
    public static readonly Criterion InsideKeptClear = Criterion.Complaint("inside kept clear", CriteriaGroups.Pieces,
        "The inside and the doors of a house or room hold no block of another piece, save of its own, a goal, equipment or a chest.", Subject.Each(null, StampParts.House),
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Foreign), Limit.Most("foreign blocks", 0, MeasureUnit.Count, "blocks"));

    /// <summary>Every criterion on what one piece takes from another.</summary>
    public static readonly IReadOnlyList<Criterion> All = [PropKeepsItsBlocks, TreeKeepsItsFoot, InsideKeptClear];
}
