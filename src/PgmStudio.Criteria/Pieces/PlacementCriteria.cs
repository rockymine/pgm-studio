using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria judged over where things were put from a recipe, in the drawn image of the map.</summary>
public static class PlacementCriteria
{
    /// <summary>A tree recipe whose copies each differ in turn from their nearest one shows every turn before one repeats.</summary>
    public static readonly Criterion TreeTurnsUsed = Criterion.Complaint("tree turns used", CriteriaGroups.Pieces,
        "A tree recipe whose copies each stand at another turn than their nearest one shows every turn before one repeats.", Subject.Each(PieceKinds.Tree), new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.UnusedTurns), Limit.Most("turns unused", 0, MeasureUnit.Count, "turns")) with { Fix = "For example, set another `turn` on one of the two nearest copies." };

    /// <summary>The nearest other copy of a tree recipe stands at another turn.</summary>
    public static readonly Criterion NearestTreeTurned = Criterion.Complaint("nearest tree turned", CriteriaGroups.Pieces,
        "The nearest other copy of a tree recipe stands at another turn.", Subject.Each(PieceKinds.Tree), "nearestCopyTurned") with { Fix = "For example, set another `turn` on one of the two copies." };

    /// <summary>Every placement criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [TreeTurnsUsed, NearestTreeTurned];
}
