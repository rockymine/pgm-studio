using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria an enclosure is judged by: what it holds, its void and its bedrock.</summary>
public static class EnclosureCriteria
{
    /// <summary>An enclosure's columns hold a block of a spawn, wool room or goal.</summary>
    public static readonly Criterion EnclosureHoldsObjective = Criterion.Complaint("enclosure holds goal", CriteriaGroups.Pieces,
        "An enclosure's columns hold a block of a spawn, wool room or goal.", Subject.Each(PieceKinds.Enclosure), "holdsAnObjective") with { Against = Other.AnyOf(PieceKinds.Objectives), Fix = "For example, move the enclosure over the spawn, wool room or goal." };

    /// <summary>An enclosure has void beside its floor, open from the bottom of the world to its roof.</summary>
    public static readonly Criterion EnclosureVoidOpen = Criterion.Complaint("enclosure void open", CriteriaGroups.Pieces,
        "An enclosure has void beside its floor, and no column of it holds a block under the roof.", Subject.Each(PieceKinds.Enclosure), new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.ClosedVoid),
        Limit.Most("closed columns", 0, MeasureUnit.Columns)) with { Alias = LayoutRules.LaneVoidClosed };

    /// <summary>An enclosure is closed in by its bedrock ring, its fill and its roof's slab.</summary>
    public static readonly Criterion EnclosureInBedrock = Criterion.Complaint("enclosure in bedrock", CriteriaGroups.Pieces,
        "The ring and the roof slab of an enclosure are bedrock, and no block of its fill is air.", Subject.Map,
        new MeasureAsked(MeasureName.Cover, MeasureWay.Neighbours, MeasureValue.Count, MeasuredPlaces.EnclosureRim), Limit.Most("blocks missing", 0, MeasureUnit.Count, "blocks")) with { Alias = LayoutRules.EnclosureNotBedrock };

    /// <summary>Every enclosure criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [EnclosureHoldsObjective, EnclosureVoidOpen, EnclosureInBedrock];
}
