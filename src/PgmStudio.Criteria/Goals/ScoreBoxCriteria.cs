using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a player runs level into a score box and scores directly behind its cobweb.</summary>
public static class ScoreBoxCriteria
{
    /// <summary>The floor under a score box's cobweb meets the ground before it without a step.</summary>
    public static readonly Criterion ScoreBoxLevel = Criterion.Complaint("scoreBoxLevel", CriteriaGroups.Goals,
        "The floor under a score box's cobweb meets the ground before it without a step.", Subject.Each(PieceKinds.ScoreBox), "doorFloorLevel");

    /// <summary>A scoring zone starts directly behind its cobweb and holds none of it.</summary>
    public static readonly Criterion ScoreZoneBehindWeb = Criterion.Complaint("scoreZoneBehindWeb", CriteriaGroups.Goals,
        "A scoring zone starts directly behind its cobweb and holds none of it.", Subject.Each(PieceKinds.ScoreBox), "zoneBehindDoor");

    /// <summary>Every score box criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [ScoreBoxLevel, ScoreZoneBehindWeb];
}
