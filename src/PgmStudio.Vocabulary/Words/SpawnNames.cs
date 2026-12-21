namespace PgmStudio.Vocabulary;

/// <summary>The ids a team's spawns are written under, which the generator writes, the XML writer orders and the
/// Configure steps draw. A team's first spawn is <c>{team}-spawn</c> and every further one numbers the stem
/// (<c>{team}-spawn2</c>), because <c>{team}-spawn-N</c> names the rectangles of the first one's protection. The
/// stem is the spawn's protection region and the stem with <c>-point</c> its point.</summary>
public static class SpawnNames
{
    private const string Spawn = "-spawn";
    private const string PointSuffix = "-point";

    /// <summary>The stem of <paramref name="team"/>'s <paramref name="ordinal"/>-th spawn, counted from 1.</summary>
    public static string Stem(string team, int ordinal) => ordinal == 1 ? $"{team}{Spawn}" : $"{team}{Spawn}{ordinal}";

    /// <summary>The id of the point the spawn of <paramref name="stem"/> stands at.</summary>
    public static string Point(string stem) => $"{stem}{PointSuffix}";

    /// <summary>The stem of each spawn in <paramref name="teams"/>, a team listed once per spawn in the order they
    /// are stated, so a team's second entry takes its second stem.</summary>
    public static IReadOnlyList<string> Stems(IEnumerable<string> teams)
    {
        var stated = new Dictionary<string, int>();
        return [.. teams.Select(team => Stem(team, stated[team] = stated.GetValueOrDefault(team) + 1))];
    }

    /// <summary>True for a stem of <paramref name="team"/>'s: <c>{team}-spawn</c> or <c>{team}-spawnN</c>, N all
    /// digits.</summary>
    public static bool IsStem(string team, string stem)
    {
        if (!stem.StartsWith(team + Spawn, StringComparison.Ordinal)) return false;
        var tail = stem[(team.Length + Spawn.Length)..];
        return tail.All(char.IsDigit);
    }

    /// <summary>The stem of a spawn point id of any team (<c>…-spawn-point</c>, <c>…-spawnN-point</c>), or null
    /// for an id that names no spawn point.</summary>
    public static string? StemOf(string pointId)
    {
        if (!pointId.EndsWith(PointSuffix, StringComparison.Ordinal)) return null;
        var stem = pointId[..^PointSuffix.Length];
        return stem.TrimEnd("0123456789".ToCharArray()).EndsWith(Spawn, StringComparison.Ordinal) ? stem : null;
    }

    /// <summary>True for a spawn point id of any team.</summary>
    public static bool IsPoint(string id) => StemOf(id) is not null;
}
