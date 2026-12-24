using PgmStudio.Measures;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria asked of trees alone, before one is laid and again on the finished map.</summary>
public static class TreeCriteria
{
    /// <summary>The least share of the ground round a tree's foot a tree roots in.</summary>
    public const double SoilLeast = 0.5;

    /// <summary>A tree shares no block and no block face with another tree.</summary>
    public static readonly Criterion TreesApart = new("trees apart", CriteriaGroups.Pieces, "A tree shares no block and no block face with another tree.",
        Subject.Each(PieceKinds.Tree), null, Severity.Decline, [], Against: PieceKinds.Tree, Relation: "sharesNoFace", Alias: DressingRules.TreesTouch);

    /// <summary>A tree stands among soil.</summary>
    public static readonly Criterion TreeOnSoil = Criterion.Complaint("tree on soil", CriteriaGroups.Pieces,
        "The ground round a tree's foot is soil for at least the limit, where a rim of another block does not count.", Subject.Each(PieceKinds.Tree, StampParts.Foot),
        new MeasureAsked(MeasureName.Cover, MeasureWay.Neighbours, MeasureValue.Ratio), Limit.Least(nameof(SoilLeast), SoilLeast, MeasureUnit.Share))
        with { Against = BlockGroups.RootingSoil, Alias = DressingRules.TreeOnBareGround };

    /// <summary>Every criterion asked of trees alone, in the order they are asked.</summary>
    public static readonly IReadOnlyList<Criterion> All = [TreesApart, TreeOnSoil];
}
