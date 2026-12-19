using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Criteria;

/// <summary>The criteria a map's intent answers by what it states: an observer spawn, and objectives named so players tell them apart.</summary>
public static class StatementCriteria
{
    /// <summary>The intent states where observers spawn.</summary>
    public const string ObserverStated = "observerStated";

    /// <summary>Every control point is named with a compass word or a team.</summary>
    public const string PointNamed = "pointNamed";

    /// <summary>Every statement criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<string> All = [ObserverStated, PointNamed];

    /// <summary>The words that name where on a map a point stands.</summary>
    public static readonly IReadOnlyList<string> Compass = ["north", "south", "east", "west", "centre", "center", "middle", "mid"];

    /// <summary>A statement at fault, with what it names.</summary>
    /// <param name="Criterion">The criterion failed.</param>
    /// <param name="Subject">The thing it names, or the map.</param>
    /// <param name="Says">What the intent states there.</param>
    public sealed record StatementJudgement(string Criterion, string Subject, string Says);

    /// <summary>Every statement of <paramref name="intent"/> at fault.</summary>
    public static IReadOnlyList<StatementJudgement> Judge(MapIntent intent)
    {
        var faults = new List<StatementJudgement>();
        if (intent.Observer is null) faults.Add(new StatementJudgement(ObserverStated, "map", "no observer spawn"));
        var teams = (intent.Teams ?? []).SelectMany(team => new[] { team.Id, team.Name }).Where(word => word.Length > 0).ToList();
        foreach (var point in intent.ControlPoints ?? [])
            if (!Compass.Concat(teams).Any(word => point.Name.Contains(word, StringComparison.OrdinalIgnoreCase)))
                faults.Add(new StatementJudgement(PointNamed, point.Id, point.Name.Length == 0 ? "no name, so PGM names it Hill" : point.Name));
        return faults;
    }
}
