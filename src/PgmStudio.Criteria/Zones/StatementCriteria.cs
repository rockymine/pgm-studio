using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria a map's intent answers by what it states: an observer spawn and its place, and objectives named so players tell them apart.</summary>
public static class StatementCriteria
{
    /// <summary>The intent states where observers spawn.</summary>
    public static readonly Criterion ObserverStated = Criterion.Complaint("observer stated", CriteriaGroups.Zones,
        "The intent states where observers spawn.", Subject.Map, "observerStated") with { Fix = "For example, state the observer's `x` and `z` in the intent." };

    /// <summary>Every control point is named with a compass word or a team.</summary>
    public static readonly Criterion PointNamed = Criterion.Complaint("point named", CriteriaGroups.Zones,
        "Every control point is named with a compass word or a team.", Subject.Map, "pointsNamed") with { Fix = "For example, name the control point after a compass word, such as north." };

    /// <summary>The observer stand stands at the height the intent states, with nothing the map builds in its way.</summary>
    public static readonly Criterion ObserverAtHeight = Criterion.Complaint("observer at height", CriteriaGroups.Zones,
        "The observer stand stands at its stated height.", Subject.Map, "observerAtHeight") with { Alias = ExportRules.ObserverSeated };

    /// <summary>The most blocks the observer may stand off the middle line.</summary>
    public const int ObserverMost = 2;

    /// <summary>The observer spawns within two blocks of the middle line between the teams.</summary>
    public static readonly Criterion ObserverBetweenTeams = new Criterion("observer between teams", CriteriaGroups.Zones,
        "The observer spawns at most 2 blocks off the middle line between the teams.", Subject.Map, null, Severity.Complaint,
        [Limit.Most(nameof(ObserverMost), ObserverMost, MeasureUnit.Blocks)], Relation: "observerBetweenTeams") with { Fix = "For example, move the observer onto the middle line between the teams." };

    /// <summary>Every statement criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [ObserverStated, PointNamed, ObserverAtHeight, ObserverBetweenTeams];
}
