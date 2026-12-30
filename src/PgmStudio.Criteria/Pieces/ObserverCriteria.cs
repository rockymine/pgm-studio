using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria an observer stand's sign holders are judged by against the ground it stands over.</summary>
public static class ObserverCriteria
{
    /// <summary>An observer stand over the ground's extent carries at least two sign holders.</summary>
    public static readonly Criterion ObserverHoldersOverMap = Criterion.Complaint("observer holders over map", CriteriaGroups.Pieces,
        "An observer stand over the ground's extent carries at least two sign holders.", Subject.Each(PieceKinds.Observer), new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Parts),
        Limit.Least(nameof(OverMapHolders), OverMapHolders, MeasureUnit.Count, "parts")) with { Against = StampParts.Holders, Fix = "For example, add a second entry to the observer's `signHolders`." };

    /// <summary>No piece owns a block in the two courses observers spawn into.</summary>
    public static readonly Criterion ObserverPointClear = Criterion.Complaint("observer point clear", CriteriaGroups.Pieces,
        "No piece owns a block in the two courses observers spawn into.", Subject.Each(PieceKinds.Observer), "pointClear") with { Fix = "For example, move the piece off the observer's spawn point." };

    /// <summary>Every observer criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [ObserverHoldersOverMap, ObserverPointClear];

    /// <summary>The fewest sign holders a stand over the ground's extent carries.</summary>
    public const int OverMapHolders = 2;
}
