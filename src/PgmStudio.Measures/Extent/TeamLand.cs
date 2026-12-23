using PgmStudio.Geom;

namespace PgmStudio.Measures;

/// <summary>The land of one of two teams, from its front in the middle of the map to its back.</summary>
/// <param name="Team">The team whose land it is.</param>
/// <param name="Middle">The point halfway between the two teams' spawns.</param>
/// <param name="Backward">The direction from the middle to the team's spawns.</param>
/// <param name="Front">How far from the middle the land starts, in blocks.</param>
/// <param name="Back">How far from the middle the land ends, in blocks.</param>
/// <param name="Shared">The land both teams stand on.</param>
public sealed record TeamLand(string Team, Vec3 Middle, Vec3 Backward, double Front, double Back, Columns Shared)
{
    /// <summary>The front share of the land lying before a point; negative in front of all of it.</summary>
    public double Share(double x, double z) => ((new Vec3(x, 0, z) - Middle).Dot(Backward) - Front) / (Back - Front);

    internal static IReadOnlyList<TeamLand> Of(Space space, string start)
    {
        if (space.World is not { } world) return [];
        var teams = space.Placed.Where(placed => placed.Word == start).GroupBy(spawn => spawn.Team, StringComparer.OrdinalIgnoreCase)
            .Select(team => (Team: team.Key, Start: new Vec3(team.Average(spawn => Centre(spawn)[0]), 0, team.Average(spawn => Centre(spawn)[1])))).ToList();
        if (teams.Count != 2 || teams[0].Start == teams[1].Start) return [];
        var pieces = Extent.Land(world, space.Record, new HashSet<(int X, int Z)>(), space.Zones.Floor).Components();
        var middle = new Vec3(teams.Average(team => team.Start.X), 0, teams.Average(team => team.Start.Z));
        return [.. teams.Select(team => Behind(team.Team, team.Start, middle, pieces)).OfType<TeamLand>()];
    }

    private static TeamLand? Behind(string team, Vec3 spawn, Vec3 middle, IReadOnlyList<Columns> pieces)
    {
        var backward = (spawn - middle).Normalized;
        double Depth(Column cell) => (new Vec3(cell.Centre[0], 0, cell.Centre[1]) - middle).Dot(backward);
        var shared = Columns.Empty;
        var depths = new List<double>();
        foreach (var piece in pieces)
        {
            var own = piece.Select(Depth).Where(depth => depth >= 0).ToList();
            if (own.Count == piece.Count || piece.Contains(Column.Holding(spawn.X, spawn.Z))) depths.AddRange(own);
            else if (own.Count > 0) shared = shared.Union(piece);
        }
        return depths.Count > 0 && depths.Max() > depths.Min() ? new TeamLand(team, middle, backward, depths.Min(), depths.Max(), shared) : null;
    }

    private static double[] Centre(Placed placed) => new Column(placed.Seat.X, placed.Seat.Z).Centre;
}

/// <summary>Reads the land of the teams of a map.</summary>
public static class TeamLands
{
    /// <summary>The land of each team of a map with two, each starting at a <paramref name="start"/>, or none.</summary>
    public static IReadOnlyList<TeamLand> Of(Space space, string start) => space.Once($"{nameof(TeamLands)} {start}", () => TeamLand.Of(space, start));
}
