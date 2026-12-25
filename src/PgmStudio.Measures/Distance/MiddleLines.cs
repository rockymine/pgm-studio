using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>The middle lines between the teams' spawns, and how far the observer spawns off them.</summary>
public static class MiddleLines
{
    /// <summary>The observer's place and the middle line nearest it, or null without an observer or two spawns.</summary>
    public static (Pt At, HalfPlane Line)? Nearest(Space space)
    {
        if (space.Standing?.Intent.Observer is not { Point: var at }) return null;
        var spawns = space.Stated.Spawns.DistinctBy(spawn => spawn.Team, StringComparer.OrdinalIgnoreCase)
            .Select(spawn => (spawn.Point.X, spawn.Point.Z)).Distinct().ToList();
        if (spawns.Count < 2) return null;
        return (at, Between(space.Stated.Symmetry ?? space.Mirror ?? Fold.None, spawns).MinBy(line => line.Away(at.X, at.Z)));
    }

    private static IEnumerable<HalfPlane> Between(Fold fold, IReadOnlyList<(double X, double Z)> spawns)
    {
        var (centreX, centreZ) = fold.Order > 1
            ? (fold.CentreX, fold.CentreZ)
            : (spawns.Average(spawn => spawn.X), spawns.Average(spawn => spawn.Z));
        var round = spawns.OrderBy(spawn => Heading.YawTo(centreX, centreZ, spawn.X, spawn.Z)).ToList();
        var lines = round.Select((spawn, index) => HalfPlane.Between(spawn, round[(index + 1) % round.Count])).ToList();
        var turned = fold.Mode is FoldMode.Rot180 or FoldMode.Rot90;
        return turned ? lines.Concat(lines.Select(line => line.OnAxis()).OfType<HalfPlane>()) : lines;
    }
}
