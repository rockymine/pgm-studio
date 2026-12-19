using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Pgm.Authoring;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a team walks out of its spawn and that nothing is built into its spawn point.</summary>
public static class SpawnCriteria
{
    /// <summary>From each spawn point a player walks past every spawn room placing no block.</summary>
    public const string SpawnWalksOut = "spawnWalksOut";

    /// <summary>No thing owns a block in the two courses a player spawns into.</summary>
    public const string SpawnPointClear = "spawnPointClear";

    /// <summary>Every spawn criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<string> All = [SpawnWalksOut, SpawnPointClear];

    /// <summary>Every spawn at fault, with its spawn point's block or the blocks built into it.</summary>
    public static IReadOnlyList<PieceJudgement> Judge(WorldProvenance record, MapIntent intent, WalkGround ground)
    {
        var faults = new List<PieceJudgement>();
        var spawns = SymmetryExpander.Expand(intent).Spawns;
        var rooms = spawns.Where(spawn => spawn.Protection.Count > 0)
            .SelectMany(spawn => Columns.Of(spawn.Protection.Select(RegionSpan.Blocks).ToList()))
            .Select(column => (column.X, column.Z)).ToHashSet();
        foreach (var spawn in spawns)
        {
            var (x, y, z) = ((int)Math.Floor(spawn.Point.X), (int)Math.Floor(spawn.Point.Y), (int)Math.Floor(spawn.Point.Z));
            var built = Enumerable.Range(y, Walk.Headroom)
                .Where(course => record.ClaimAt(x, course, z) is { Owner: not null })
                .Select(course => (x, course, z)).ToList();
            if (built.Count > 0) faults.Add(new PieceJudgement(SpawnPointClear, spawn.Stamp.ToString(), null, built));
            if (ground.Nearest((x, z), y) is not { } seat) continue;
            var outside = Walk.Field(seat, ground, WalkAim.Reach)
                .Any(reached => reached.Value.Blocks == 0 && !rooms.Contains((reached.Key.X, reached.Key.Z)));
            if (!outside) faults.Add(new PieceJudgement(SpawnWalksOut, spawn.Stamp.ToString(), null, [(seat.X, seat.Y - 1, seat.Z)]));
        }
        return faults;
    }
}
