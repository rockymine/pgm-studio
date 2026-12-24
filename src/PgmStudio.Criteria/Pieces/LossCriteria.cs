using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a prop keeps most of the blocks it laid when later pieces are built.</summary>
public static class LossCriteria
{
    /// <summary>The share of its blocks a prop may lose to other pieces.</summary>
    public const double PropLoss = 0.33;

    /// <summary>The share of its crown a tree may lose without a complaint.</summary>
    public const double CrownLoss = 0.5;

    /// <summary>A boulder, house or object loses at most the share <see cref="PropLoss"/> of its blocks to other pieces.</summary>
    public static readonly Criterion PropKeepsItsBlocks = new("prop keeps its blocks", CriteriaGroups.Pieces,
        "A boulder, object or house that is no spawn or wool room loses at most the share PropLoss of its blocks to other pieces.",
        Subject.Map with { Only = [PieceKinds.Boulder, PieceKinds.House, PieceKinds.Object], Without = PieceKinds.HouseUses },
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.LostByAProp),
        Severity.Decline, [Limit.Most(nameof(PropLoss), PropLoss, MeasureUnit.Share)]);

    /// <summary>A cloud hangs in open air.</summary>
    public static readonly Criterion CloudInOpenAir = Whole("cloud in open air", "No block stands in the place of a block of a cloud.", PieceKinds.Cloud, DressingRules.PropCut);

    /// <summary>A chest is set in a free place.</summary>
    public static readonly Criterion ChestInAFreePlace = Whole("chest in a free place", "No block stands in the place of a chest.", PieceKinds.Chest, DressingRules.GroundTaken);

    /// <summary>A tree keeps every block of its trunk.</summary>
    public static readonly Criterion TreeKeepsItsTrunk = new("tree keeps its trunk", CriteriaGroups.Pieces,
        "Other pieces take no block of a tree's trunk.", Subject.Map with { Only = [PieceKinds.Tree] },
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.LostByAProp),
        Severity.Decline, [Limit.Most("trunk lost", 0, MeasureUnit.Share)], Against: StampParts.Trunk);

    /// <summary>A tree's trunk stands over the ground.</summary>
    public static readonly Criterion TrunkOverGround = Criterion.Complaint("trunk over the ground", CriteriaGroups.Pieces,
        "The ground holds no block of a tree's trunk.", Subject.Each(PieceKinds.Tree, StampParts.Trunk),
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Lost),
        Limit.Most("trunk in the ground", 0, MeasureUnit.Count, "blocks")) with { Against = Other.AnyOf(PieceKinds.OfTheGround) };

    /// <summary>A tree loses at most the share <see cref="CrownLoss"/> of its crown to other pieces.</summary>
    public static readonly Criterion TreeKeepsItsCrown = Criterion.Complaint("tree keeps its crown", CriteriaGroups.Pieces,
        "A tree loses at most the share CrownLoss of its crown to other pieces.", Subject.Map with { Only = [PieceKinds.Tree] },
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.LostByAProp),
        Limit.Most(nameof(CrownLoss), CrownLoss, MeasureUnit.Share)) with { Against = StampParts.Crown };

    /// <summary>A tree, boulder or object keeps a block of its foot.</summary>
    public static readonly Criterion TreeKeepsItsFoot = Criterion.Complaint("tree keeps its foot", CriteriaGroups.Pieces,
        "Other pieces leave a tree, boulder or object at least one block of its foot.", Subject.Map with { Only = [PieceKinds.Tree, PieceKinds.Boulder, PieceKinds.Object] },
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.LostByAProp),
        Limit.Most("foot lost", 0.99, MeasureUnit.Share)) with { Against = StampParts.Foot };

    /// <summary>The inside of a house or room holds no block of a piece that is not its own.</summary>
    public static readonly Criterion InsideKeptClear = Criterion.Complaint("inside kept clear", CriteriaGroups.Pieces,
        "The inside and the doors of a house or room hold no block of another piece, save of its own, a goal, equipment or a chest.", Subject.Each(null, StampParts.House),
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Foreign), Limit.Most("foreign blocks", 0, MeasureUnit.Count, "blocks"));

    /// <summary>The finished map holds every block of a house and a boulder.</summary>
    public static readonly Criterion PropStandsWhole = new("prop stands whole", CriteriaGroups.Pieces,
        "The finished map holds every block a house or a boulder states.", Subject.Map with { Only = [PieceKinds.House, PieceKinds.Boulder] },
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Missing), null,
        [Limit.Most("blocks missing", 0, MeasureUnit.Count, "blocks")]);

    /// <summary>The criteria on what a prop loses, asked at its placement too.</summary>
    public static readonly IReadOnlyList<Criterion> OfProps = [CloudInOpenAir, ChestInAFreePlace, PropKeepsItsBlocks, TreeKeepsItsTrunk, TrunkOverGround, TreeKeepsItsCrown, TreeKeepsItsFoot];

    /// <summary>Every criterion on what one piece takes from another.</summary>
    public static readonly IReadOnlyList<Criterion> All = [.. OfProps, PropStandsWhole, InsideKeptClear];

    private static Criterion Whole(string name, string asks, string kind, string alias) =>
        new(name, CriteriaGroups.Pieces, asks, Subject.Map with { Only = [kind] }, new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Lost), Severity.Decline,
            [Limit.Most("blocks taken", 0, MeasureUnit.Count, "blocks")], Alias: alias);
}
