
namespace PgmStudio.Measures;

internal static class Statements
{
    internal static readonly IReadOnlyList<string> Compass = ["north", "south", "east", "west", "centre", "center", "middle", "mid"];

    internal static readonly IReadOnlyDictionary<string, TakesReading> All = new Dictionary<string, TakesReading>
    {
        ["observerStated"] = ObserverStated,
        ["pointsNamed"] = PointsNamed,
        ["observerAtHeight"] = ObserverAtHeight,
    };

    private static IEnumerable<Reading>? ObserverStated(Space space, Subject map, Other? against, int broken) =>
        space.Standing?.Intent is { } intent ? [new(intent.Observer is not null, Says: "no observer spawn", Where: [])] : null;

    private static IEnumerable<Reading>? ObserverAtHeight(Space space, Subject map, Other? against, int broken)
    {
        if (space is not { World: not null, Standing: { Intent.Observer: { } stated, Observer: { } stands } }) return null;
        var (x, z) = ((int)stands.Point.X, (int)stands.Point.Z);
        var (wanted, floor) = (Math.Max(1, (int)Math.Round(stated.Point.Y, MidpointRounding.AwayFromZero)), (int)stands.Point.Y - 1);
        return [new(floor <= wanted, Where: [(x, floor, z)], Says: $"stated at y{wanted} and built at y{floor} at ({x}, {z})")];
    }

    private static IEnumerable<Reading>? PointsNamed(Space space, Subject map, Other? against, int broken)
    {
        if (space.Standing?.Intent is not { ControlPoints: { Count: > 0 } points } intent) return null;
        var words = Compass.Concat((intent.Teams ?? []).SelectMany(team => new[] { team.Id, team.Name }).Where(word => word.Length > 0)).ToList();
        return points.Select(point => new Reading(words.Any(word => point.Name.Contains(word, StringComparison.OrdinalIgnoreCase)), Where: [],
            Says: point.Name.Length == 0 ? "no name, so PGM names it Hill" : point.Name, Subject: Subject.Region(point.Id)));
    }
}
