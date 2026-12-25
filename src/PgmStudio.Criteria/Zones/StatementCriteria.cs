using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria a map's intent answers by what it states: an observer spawn and its place, and objectives named so players tell them apart.</summary>
public static class StatementCriteria
{
    /// <summary>The intent states where observers spawn.</summary>
    public static readonly Criterion ObserverStated = Criterion.Complaint("observer stated", CriteriaGroups.Zones,
        "The intent states where observers spawn.", Subject.Map, "observerStated");

    /// <summary>Every control point is named with a compass word or a team.</summary>
    public static readonly Criterion PointNamed = Criterion.Complaint("point named", CriteriaGroups.Zones,
        "Every control point is named with a compass word or a team.", Subject.Map, "pointsNamed");

    /// <summary>The observer stand stands at the height the intent states, with nothing the map builds in its way.</summary>
    public static readonly Criterion ObserverAtHeight = Criterion.Complaint("observer at height", CriteriaGroups.Zones,
        "The observer stand stands at its stated height.", Subject.Map, "observerAtHeight") with { Alias = ExportRules.ObserverSeated };

    /// <summary>The most blocks the observer may stand off the middle line.</summary>
    public const int ObserverMost = 2;

    /// <summary>The observer spawns within two blocks of the middle line between the teams.</summary>
    public static readonly Criterion ObserverBetweenTeams = new("observer between teams", CriteriaGroups.Zones,
        "The observer spawns at most 2 blocks off the middle line between the teams.", Subject.Map,
        new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least, MeasuredPlaces.MiddleLine), Severity.Complaint,
        [Limit.Most(nameof(ObserverMost), ObserverMost, MeasureUnit.Blocks)]);

    /// <summary>Every statement criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [ObserverStated, PointNamed, ObserverAtHeight, ObserverBetweenTeams];
}
