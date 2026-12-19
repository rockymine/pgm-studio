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

    /// <summary>A player spawns facing within <see cref="Facing"/> degrees of a nearest way out of the spawn rooms.</summary>
    public const string SpawnFacesWayOut = "spawnFacesWayOut";

    /// <summary>How far, in degrees, a spawn's yaw may turn from its way out.</summary>
    public const double Facing = 45;

    /// <summary>Every spawn criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<string> All = [SpawnWalksOut, SpawnPointClear, SpawnFacesWayOut];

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
                .Where(reached => reached.Value.Blocks == 0 && !rooms.Contains((reached.Key.X, reached.Key.Z))).ToList();
            if (outside.Count == 0)
            {
                faults.Add(new PieceJudgement(SpawnWalksOut, spawn.Stamp.ToString(), null, [(seat.X, seat.Y - 1, seat.Z)]));
                continue;
            }
            if (!rooms.Contains((seat.X, seat.Z))) continue;
            var nearest = outside.Min(reached => reached.Value.Distance);
            var doors = outside.Where(reached => reached.Value.Distance <= nearest + 1).Select(reached => reached.Key).ToList();
            if (doors.All(door => Math.Abs(Heading.Wrap(spawn.Yaw - Heading.YawTo(spawn.Point.X, spawn.Point.Z, door.X + 0.5, door.Z + 0.5))) > Facing))
                faults.Add(new PieceJudgement(SpawnFacesWayOut, spawn.Stamp.ToString(), null,
                    [(seat.X, seat.Y - 1, seat.Z), .. doors.Select(door => (door.X, door.Y - 1, door.Z))]));
        }
        return faults;
    }
}
