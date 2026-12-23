using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria an enclosure is judged by against the objectives it holds.</summary>
public static class EnclosureCriteria
{
    /// <summary>An enclosure's columns hold a block of a spawn, wool room or goal.</summary>
    public static readonly Criterion EnclosureHoldsObjective = Criterion.Complaint("enclosure holds objective", CriteriaGroups.Pieces,
        "An enclosure's columns hold a block of a spawn, wool room or goal.", Subject.Each(PieceKinds.Enclosure), "holdsAnObjective") with { Against = Other.AnyOf(PieceKinds.Objectives) };

    /// <summary>An enclosure has void beside its floor, open from the bottom of the world to its roof.</summary>
    public static readonly Criterion EnclosureVoidOpen = Criterion.Complaint("enclosure void open", CriteriaGroups.Pieces,
        "An enclosure has void beside its floor, and no column of it holds a block under the roof.", Subject.Each(PieceKinds.Enclosure), new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.ClosedVoid),
        Limit.Most("closed columns", 0, MeasureUnit.Columns)) with { Alias = LayoutRules.LaneVoidClosed };

    /// <summary>Every enclosure criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [EnclosureHoldsObjective, EnclosureVoidOpen];
}
