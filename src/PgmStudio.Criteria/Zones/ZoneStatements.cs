using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>What the intent states about building: the columns players may build in and where each of two teams stands.</summary>
/// <param name="Zone">Every column of the build areas, symmetry copies included, less the holes.</param>
/// <param name="First">The first team's spawns, defended wools, destroyables and cores.</param>
/// <param name="Second">The second team's things.</param>
/// <param name="OverVoid">Whether players build only over void outside the zone.</param>
/// <param name="Spawns">Every spawn point, symmetry copies included.</param>
/// <param name="Floor">The course void is read from: the kill height, else 0.</param>
public sealed record ZoneStatements(
    IReadOnlySet<(int X, int Z)> Zone, IReadOnlyList<(double X, double Z)> First, IReadOnlyList<(double X, double Z)> Second,
    bool OverVoid, IReadOnlyList<Pt>? Spawns = null, int Floor = 0)
{
    /// <summary>The statements of the intent <paramref name="standing"/> answers for; a map without two teams states no team things.</summary>
    public static ZoneStatements Of(Standing standing)
    {
        var intent = standing.Intent;
        var expanded = SymmetryExpander.Expand(intent);
        var holes = (expanded.Build?.Holes ?? []).SelectMany(hole => Columns.Of(RegionSpan.Blocks(hole)).Select(column => (column.X, column.Z))).ToHashSet();
        var zone = (expanded.Build?.Areas ?? []).SelectMany(area => area.Cells()).Where(cell => !holes.Contains(cell)).ToHashSet();
        var (first, second) = Teams(standing);
        return new ZoneStatements(zone, first, second, (intent.Build ?? new BuildIntent()).ModeFor(intent) == BuildModes.Void,
            [.. expanded.Spawns.Select(standing.PointOf)],
            Math.Max(0, intent.KillHeight ?? 0));
    }

    /// <summary>Where each of the two teams stands, symmetry copies included; both empty without exactly two teams.</summary>
    public static (IReadOnlyList<(double X, double Z)> First, IReadOnlyList<(double X, double Z)> Second) Teams(Standing standing)
    {
        var expanded = SymmetryExpander.Expand(standing.Intent);
        var teams = (expanded.Teams ?? []).Select(team => team.Id).ToList();
        if (teams.Count != 2) return ([], []);
        return (Things(standing, expanded, teams[0]), Things(standing, expanded, teams[1]));
    }

    private static List<(double X, double Z)> Things(Standing standing, MapIntent expanded, string team) =>
    [
        .. expanded.Spawns.Where(spawn => Same(spawn.Team, team)).Select(standing.PointOf).Select(point => (point.X, point.Z)),
        .. (expanded.Wools ?? []).Where(wool => Same(wool.Owner, team)).Select(standing.PointOf).Select(point => (point.X, point.Z)),
        .. (expanded.Destroyables ?? []).Where(goal => Same(goal.Owner, team)).Select(goal => (goal.Anchor.X, goal.Anchor.Z)),
        .. (expanded.Cores ?? []).Where(goal => Same(goal.Owner, team)).Select(goal => (goal.Anchor.X, goal.Anchor.Z)),
    ];

    private static bool Same(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
