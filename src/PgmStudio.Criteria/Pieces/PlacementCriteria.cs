using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria judged over where things were put from a recipe, in the drawn image of the map.</summary>
public static class PlacementCriteria
{
    /// <summary>A tree recipe placed several times shows every turn before one turn repeats.</summary>
    public static readonly Criterion TreeTurnsUsed = Criterion.Complaint("treeTurnsUsed", CriteriaGroups.Pieces,
        "A tree recipe placed several times shows every turn before one turn repeats.", Subject.Each(PieceKinds.Tree), "extent turns unused", Limit.Most("turns unused", 0, "turns")) with { WhenBuilt = true };

    /// <summary>The nearest other copy of a tree recipe stands at another turn.</summary>
    public static readonly Criterion NearestTreeTurned = Criterion.Complaint("nearestTreeTurned", CriteriaGroups.Pieces,
        "The nearest other copy of a tree recipe stands at another turn.", Subject.Each(PieceKinds.Tree), "nearestCopyTurned") with { WhenBuilt = true };

    /// <summary>Every placement criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [TreeTurnsUsed, NearestTreeTurned];
}
