using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria an enclosure is judged by against the objectives it holds.</summary>
public static class EnclosureCriteria
{
    /// <summary>An enclosure's columns hold a block of a spawn, wool room or goal.</summary>
    public static readonly Criterion EnclosureHoldsObjective = Criterion.Complaint("enclosureHoldsObjective", CriteriaGroups.Pieces,
        "An enclosure's columns hold a block of a spawn, wool room or goal.", Subject.Each(PieceKinds.Enclosure), "holdsAnObjective");

    /// <summary>Every enclosure criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [EnclosureHoldsObjective];
}
