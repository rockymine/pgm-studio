using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The walk from a spawn or wool to the crossing of its team.</summary>
public static class CrossingWays
{
    /// <summary>The walk from each authored spawn or wool to the build region past its crossing, or null without one.</summary>
    /// <param name="space">What may be read.</param>
    /// <param name="word">The kind of piece walked from.</param>
    public static IReadOnlyList<(string Id, int Blocks, (int X, int Z) End)>? From(Space space, string word) =>
        space is not { Ground: { } ground, Standing: { } standing } || RegionCount.Of(space, BoardRegions.Crossing) is not { Count: > 0 } crossings ? null
        : space.Once($"{nameof(CrossingWays)} {word}", () =>
        {
            var things = word == PieceKinds.Spawn
                ? standing.Intent.Spawns.Select(spawn => (spawn.Id, spawn.Stamp, spawn.Team, At: standing.PointOf(spawn)))
                : (standing.Intent.Wools ?? []).Select(wool => (wool.Id, wool.Stamp, Team: wool.Owner, At: standing.PointOf(wool)));
            return (IReadOnlyList<(string, int, (int, int))>)
            [
                .. things.Where(thing => string.IsNullOrEmpty(thing.Stamp.Kind) || thing.Stamp.Image == 0)
                    .Select(thing => (thing.Id, Way: Nearest(ground, thing.At, Ends(crossings, thing.Team))))
                    .Where(thing => thing.Way is not null).Select(thing => (thing.Id, thing.Way!.Value.Blocks, thing.Way!.Value.End)),
            ];
        });

    private static List<BlockEdge> Ends(IReadOnlyList<BoardRegion> crossings, string team) =>
        [.. crossings.Where(crossing => crossing.Team is null || string.Equals(crossing.Team, team, StringComparison.OrdinalIgnoreCase)).SelectMany(crossing => crossing.Edges)];

    private static (int Blocks, (int X, int Z) End)? Nearest(WalkGround ground, Pt from, List<BlockEdge> ends)
    {
        Column Cell(double x, double z) => Column.Holding(x / ground.BlocksPerCell, z / ground.BlocksPerCell);
        if (Cell(from.X, from.Z).NearestWithin(Space.SeatReach, cell => ground.Stand(cell) is not null) is not { } seat) return null;
        var past = ends.Select(edge => edge.Outside).GroupBy(column => Cell(column.X, column.Z)).ToDictionary(cell => cell.Key, cell => cell.First());
        return Walk.Field(ground.Stand(seat)!.Value, ground).Where(reached => past.ContainsKey(reached.Key.Cell)).OrderBy(reached => reached.Value.Distance)
            .Select(reached => ((int, (int, int))?)(reached.Value.Distance, past[reached.Key.Cell])).FirstOrDefault();
    }
}
