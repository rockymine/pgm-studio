using PgmStudio.World;
using PgmStudio.Geom;

namespace PgmStudio.Measures;

internal static class Statements
{
    internal static readonly IReadOnlyList<string> Compass = ["north", "south", "east", "west", "centre", "center", "middle", "mid"];

    internal static readonly IReadOnlyDictionary<string, TakesReading> All = new Dictionary<string, TakesReading>
    {
        ["observerStated"] = ObserverStated,
        ["pointsNamed"] = PointsNamed,
        ["observerAtHeight"] = ObserverAtHeight,
        ["observerBetweenTeams"] = ObserverBetweenTeams,
    };

    private static IEnumerable<Reading>? ObserverStated(Space space, Subject map, Other? against, int broken) =>
        space.Standing?.Intent is { } intent ? [new(intent.Observer is not null, Says: "no observer spawn", Where: [])] : null;

    private static IEnumerable<Reading>? ObserverAtHeight(Space space, Subject map, Other? against, int broken)
    {
        if (space is not { World: not null, Standing: { Intent.Observer: { } stated, Observer: { } stands } }) return null;
        var (x, z) = ((int)stands.Point.X, (int)stands.Point.Z);
        if (stated.Height is null) return [];
        if (stated.Height is not Height.Absolute at)
            return [new(stated.Height.OverGround is null || HeightDifference.Ground(space.Record, x, z) is not null, Where: [(x, (int)stands.Point.Y - 1, z)],
                Says: $"stated {stated.Height.OverGround} over the ground, and there is no ground under ({x}, {z})")];
        var (wanted, floor) = (Math.Max(1, at.Y), (int)stands.Point.Y - 1);
        return [new(floor <= wanted, Where: [(x, floor, z)], Says: $"stated at y{wanted} and built at y{floor} at ({x}, {z})")];
    }

    private static IEnumerable<Reading>? ObserverBetweenTeams(Space space, Subject map, Other? against, int broken)
    {
        if (space.Standing?.Intent.Observer is not { Point: var at }) return null;
        var spawns = space.Stated.Spawns.DistinctBy(spawn => spawn.Team, StringComparer.OrdinalIgnoreCase)
            .Select(spawn => (spawn.Point.X, spawn.Point.Z)).Distinct().ToList();
        if (spawns.Count < 2) return null;

        var nearest = MiddleLines(space.Stated.Symmetry ?? space.Mirror ?? Fold.None, spawns)
            .MinBy(line => line.Away(at.X, at.Z));
        var (off, (footX, footZ)) = (nearest.Away(at.X, at.Z), nearest.Foot(at.X, at.Z));
        var stands = Column.Holding(at.X, at.Z);
        return [new(Value: off, Where: [(stands.X, (int)at.Y, stands.Z)],
            Says: FormattableString.Invariant(
                $"the observer at ({at.X:0.#}, {at.Z:0.#}) is {off:0.#} blocks off the middle line; ({footX:0.#}, {footZ:0.#}) is on it"))];
    }

    private static IEnumerable<HalfPlane> MiddleLines(Fold fold, IReadOnlyList<(double X, double Z)> spawns)
    {
        var (centreX, centreZ) = fold.Order > 1
            ? (fold.CentreX, fold.CentreZ)
            : (spawns.Average(spawn => spawn.X), spawns.Average(spawn => spawn.Z));
        var round = spawns.OrderBy(spawn => Heading.YawTo(centreX, centreZ, spawn.X, spawn.Z)).ToList();
        var lines = round.Select((spawn, index) => HalfPlane.Between(spawn, round[(index + 1) % round.Count])).ToList();
        var turned = fold.Mode is FoldMode.Rot180 or FoldMode.Rot90;
        return turned ? lines.Concat(lines.Select(line => line.OnAxis()).OfType<HalfPlane>()) : lines;
    }

    private static IEnumerable<Reading>? PointsNamed(Space space, Subject map, Other? against, int broken)
    {
        if (space.Standing?.Intent is not { ControlPoints: { Count: > 0 } points } intent) return null;
        var words = Compass.Concat((intent.Teams ?? []).SelectMany(team => new[] { team.Id, team.Name }).Where(word => word.Length > 0)).ToList();
        return points.Select(point => new Reading(words.Any(word => point.Name.Contains(word, StringComparison.OrdinalIgnoreCase)), Where: [],
            Says: point.Name.Length == 0 ? "no name, so PGM names it Hill" : point.Name, Subject: Subject.Region(point.Id)));
    }
}
