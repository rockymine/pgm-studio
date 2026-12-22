namespace PgmStudio.Measures;

internal static class Statements
{
    internal static readonly IReadOnlyList<string> Compass = ["north", "south", "east", "west", "centre", "center", "middle", "mid"];

    internal static readonly IReadOnlyDictionary<string, TakesReading> All = new Dictionary<string, TakesReading>
    {
        ["observerStated"] = ObserverStated,
        ["pointsNamed"] = PointsNamed,
    };

    private static IEnumerable<Reading>? ObserverStated(Space space, Subject map, string? against, int broken) =>
        space.Standing?.Intent is { } intent ? [new(intent.Observer is not null, Says: "no observer spawn", Where: [])] : null;

    private static IEnumerable<Reading>? PointsNamed(Space space, Subject map, string? against, int broken)
    {
        if (space.Standing?.Intent is not { ControlPoints: { Count: > 0 } points } intent) return null;
        var words = Compass.Concat((intent.Teams ?? []).SelectMany(team => new[] { team.Id, team.Name }).Where(word => word.Length > 0)).ToList();
        return points.Select(point => new Reading(words.Any(word => point.Name.Contains(word, StringComparison.OrdinalIgnoreCase)), Where: [],
            Says: point.Name.Length == 0 ? "no name, so PGM names it Hill" : point.Name, Subject: Subject.Region(point.Id)));
    }
}
