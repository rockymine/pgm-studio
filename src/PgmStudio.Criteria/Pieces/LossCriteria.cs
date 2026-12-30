using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a piece keeps most of the blocks it laid when later pieces are built.</summary>
public static class LossCriteria
{
    /// <summary>The share of its blocks a piece may lose to other pieces.</summary>
    public const double PieceLoss = 0.33;

    /// <summary>The share of its crown a tree may lose without a complaint.</summary>
    public const double CrownLoss = 0.5;

    /// <summary>A boulder, house or object loses at most the share <see cref="PieceLoss"/> of its blocks to other pieces.</summary>
    public static readonly Criterion PieceKeepsItsBlocks = new Criterion("piece keeps its blocks", CriteriaGroups.Pieces,
        "A boulder, object or house loses at most the share PieceLoss of its blocks to other pieces.",
        Subject.Map with { Only = [PieceKinds.Boulder, PieceKinds.House, PieceKinds.Object] },
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.LostByAPiece),
        Severity.Decline, [Limit.Most(nameof(PieceLoss), PieceLoss, MeasureUnit.Share)]) with { Fix = "For example, move the piece away from the pieces that take its blocks." };

    /// <summary>A cloud hangs in open air.</summary>
    public static readonly Criterion CloudInOpenAir = Whole("cloud in open air", "No block stands in the place of a block of a cloud.", PieceKinds.Cloud, DressingRules.PieceCut);

    /// <summary>A chest is set in a free place.</summary>
    public static readonly Criterion ChestInAFreePlace = Whole("chest in a free place", "No block stands in the place of a chest.", PieceKinds.Chest, DressingRules.GroundTaken);

    /// <summary>A tree keeps every block of its trunk.</summary>
    public static readonly Criterion TreeKeepsItsTrunk = new Criterion("tree keeps its trunk", CriteriaGroups.Pieces,
        "Other pieces take no block of a tree's trunk.", Subject.Map with { Only = [PieceKinds.Tree] },
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.LostByAPiece),
        Severity.Decline, [Limit.Most("trunk lost", 0, MeasureUnit.Share)], Against: StampParts.Trunk) with { Fix = "For example, move the tree away from the piece that takes its trunk." };

    /// <summary>A tree's trunk stands over the ground.</summary>
    public static readonly Criterion TrunkOverGround = Criterion.Complaint("trunk over the ground", CriteriaGroups.Pieces,
        "The ground holds no block of a tree's trunk.", Subject.Each(PieceKinds.Tree, StampParts.Trunk),
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Lost),
        Limit.Most("trunk in the ground", 0, MeasureUnit.Count, "blocks")) with { Against = Other.AnyOf(PieceKinds.OfTheGround), Fix = "For example, move the tree onto lower ground." };

    /// <summary>A tree loses at most the share <see cref="CrownLoss"/> of its crown to other pieces.</summary>
    public static readonly Criterion TreeKeepsItsCrown = Criterion.Complaint("tree keeps its crown", CriteriaGroups.Pieces,
        "A tree loses at most the share CrownLoss of its crown to other pieces.", Subject.Map with { Only = [PieceKinds.Tree] },
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.LostByAPiece),
        Limit.Most(nameof(CrownLoss), CrownLoss, MeasureUnit.Share)) with { Against = StampParts.Crown, Fix = "For example, move the tree away from the piece that takes its crown." };

    /// <summary>A tree, boulder or object keeps a block of its foot.</summary>
    public static readonly Criterion TreeKeepsItsFoot = Criterion.Complaint("tree keeps its foot", CriteriaGroups.Pieces,
        "Other pieces leave a tree, boulder or object at least one block of its foot.", Subject.Map with { Only = [PieceKinds.Tree, PieceKinds.Boulder, PieceKinds.Object] },
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.LostByAPiece),
        Limit.Most("foot lost", 0.99, MeasureUnit.Share)) with { Against = StampParts.Foot, Fix = "For example, move the tree, boulder or object away from the piece that takes its foot." };

    /// <summary>The inside of a house or room holds no block of a piece that is not its own.</summary>
    public static readonly Criterion InsideKeptClear = Criterion.Complaint("inside kept clear", CriteriaGroups.Pieces,
        "The inside and the doors of a house or room hold no block of another piece, save of its own, a goal, equipment or a chest.", Subject.Each(null, StampParts.House),
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Foreign), Limit.Most("foreign blocks", 0, MeasureUnit.Count, "blocks")) with { Fix = "For example, move the other piece out of the house and its doors." };

    /// <summary>The finished map holds every block of a house and a boulder.</summary>
    public static readonly Criterion PieceStandsWhole = new("piece stands whole", CriteriaGroups.Pieces,
        "The finished map holds every block a house or a boulder states.", Subject.Map with { Only = [PieceKinds.House, PieceKinds.Boulder] },
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Missing), null,
        [Limit.Most("blocks missing", 0, MeasureUnit.Count, "blocks")]);

    /// <summary>The finished map holds every block of a stated object.</summary>
    public static readonly Criterion ObjectStandsWhole = Criterion.Complaint("object stands whole", CriteriaGroups.Pieces,
        "The finished map holds every block an object states.", Subject.Map with { Only = [PieceKinds.Object] },
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Missing), Limit.Most("blocks missing", 0, MeasureUnit.Count, "blocks")) with { Fix = "For example, move the object away from what takes its blocks." };

    /// <summary>The criteria on what a piece loses, asked at its placement too.</summary>
    public static readonly IReadOnlyList<Criterion> OfPieces = [CloudInOpenAir, ChestInAFreePlace, PieceKeepsItsBlocks, TreeKeepsItsTrunk, TrunkOverGround, TreeKeepsItsCrown, TreeKeepsItsFoot];

    /// <summary>Every criterion on what one piece takes from another.</summary>
    public static readonly IReadOnlyList<Criterion> All = [.. OfPieces, PieceStandsWhole, ObjectStandsWhole, InsideKeptClear];

    /// <summary>The criterion a line of the map makes.</summary>
    /// <param name="name">The line's id.</param>
    /// <param name="kind">The kind of piece asked.</param>
    /// <param name="part">A part name, or null.</param>
    /// <param name="toGround">True for ground, false for pieces.</param>
    /// <param name="most">Largest lost share.</param>
    /// <param name="declines">True to refuse.</param>
    public static Criterion OfLine(string name, string kind, string? part, bool toGround, double most, bool declines)
    {
        var studio = All.FirstOrDefault(row => row.Name == name);
        var lost = new[] { Limit.Most("lost", most, MeasureUnit.Share) };
        var form = !toGround
            ? TreeKeepsItsCrown with { Subject = Subject.Map with { Only = [kind] }, Against = part is null ? null : new Other(part), Limits = lost }
            : most == 0
                ? TrunkOverGround with { Subject = Subject.Each(kind, part) }
                : TrunkOverGround with { Subject = Subject.Each(kind, part), Reads = new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.Lost), Limits = lost };
        return form with
        {
            Name = name, Asks = studio?.Asks ?? "A piece keeps the share of its blocks a line of the map asks for.",
            Verdict = declines ? Severity.Decline : Severity.Complaint, Alias = studio is null ? DressingRules.PlacementLine : studio.Alias, Fix = studio?.Fix,
        };
    }

    private static Criterion Whole(string name, string asks, string kind, string alias) =>
        new(name, CriteriaGroups.Pieces, asks, Subject.Map with { Only = [kind] }, new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Lost), Severity.Decline,
            [Limit.Most("blocks taken", 0, MeasureUnit.Count, "blocks")], Alias: alias);
}
