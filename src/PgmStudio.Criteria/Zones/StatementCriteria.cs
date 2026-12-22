using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.Intent;

namespace PgmStudio.Criteria;

/// <summary>The criteria a map's intent answers by what it states: an observer spawn, and objectives named so players tell them apart.</summary>
public static class StatementCriteria
{
    /// <summary>The intent states where observers spawn.</summary>
    public static readonly Criterion ObserverStated = Criterion.Complaint("observerStated", CriteriaGroups.Zones,
        "The intent states where observers spawn.", Subject.Each(PieceKinds.Observer), null);

    /// <summary>Every control point is named with a compass word or a team.</summary>
    public static readonly Criterion PointNamed = Criterion.Complaint("pointNamed", CriteriaGroups.Zones,
        "Every control point is named with a compass word or a team.", Subject.Each(PieceKinds.ControlPoint), null);

    /// <summary>Every statement criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [ObserverStated, PointNamed];

    /// <summary>The words that name where on a map a point stands.</summary>
    public static readonly IReadOnlyList<string> Compass = ["north", "south", "east", "west", "centre", "center", "middle", "mid"];

    /// <summary>Every statement of the intent at fault.</summary>
    internal static IReadOnlyList<Judgement> Judge(Space space)
    {
        if (space.Standing?.Intent is not { } intent) return [];
        var faults = new List<Judgement>();
        if (intent.Observer is null) faults.Add(ObserverStated.Fails(Subject.Map, [], "no observer spawn"));
        var teams = (intent.Teams ?? []).SelectMany(team => new[] { team.Id, team.Name }).Where(word => word.Length > 0).ToList();
        foreach (var point in intent.ControlPoints ?? [])
            if (!Compass.Concat(teams).Any(word => point.Name.Contains(word, StringComparison.OrdinalIgnoreCase)))
                faults.Add(PointNamed.Fails(Subject.Region(point.Id), [], point.Name.Length == 0 ? "no name, so PGM names it Hill" : point.Name));
        return faults;
    }
}
