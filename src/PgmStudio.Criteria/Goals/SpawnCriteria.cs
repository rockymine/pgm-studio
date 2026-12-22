using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Intent;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a team walks out of its spawn and that nothing is built into its spawn point.</summary>
public static class SpawnCriteria
{
    /// <summary>From each spawn point a player walks past every spawn room placing no block.</summary>
    public static readonly Criterion SpawnWalksOut = Criterion.Complaint("spawnWalksOut", CriteriaGroups.Goals,
        "From each spawn point a player walks past every spawn room placing no block.", Subject.Each(PieceKinds.Spawn), "distance walked");

    /// <summary>No thing owns a block in the two courses a player spawns into.</summary>
    public static readonly Criterion SpawnPointClear = Criterion.Complaint("spawnPointClear", CriteriaGroups.Goals,
        "No thing owns a block in the two courses a player spawns into.", Subject.Each(PieceKinds.Spawn), null);

    /// <summary>A player spawns facing within <see cref="Facing"/> degrees of a nearest way out of the spawn rooms.</summary>
    public static readonly Criterion SpawnFacesWayOut = Criterion.Complaint("spawnFacesWayOut", CriteriaGroups.Goals,
        "A player spawns facing within Facing degrees of a nearest way out of the spawn rooms.", Subject.Each(PieceKinds.Spawn), null, Limit.Most(nameof(Facing), Facing, "degrees"));

    /// <summary>How far, in degrees, a spawn's yaw may turn from its way out.</summary>
    public const double Facing = 45;

    /// <summary>Every spawn criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [SpawnWalksOut, SpawnPointClear, SpawnFacesWayOut];

    /// <summary>Every spawn at fault, with its spawn point's block or the blocks built into it.</summary>
    internal static IReadOnlyList<Judgement> Judge(Space space)
    {
        if (space is not { Ground: { } ground, Record: var record, Standing: { } standing }) return [];
        var faults = new List<Judgement>();
        var spawns = space.Stated.Spawns;
        var rooms = Subject.Columns(record, PieceKinds.Spawn);
        foreach (var spawn in spawns)
        {
            var point = standing.PointOf(spawn);
            var (x, y, z) = Space.BlockHolding(point);
            var built = Enumerable.Range(y, Walk.Headroom)
                .Where(course => record.BlockAt(x, course, z) is not null)
                .Select(course => (x, course, z)).ToList();
            if (built.Count > 0) faults.Add(SpawnPointClear.Fails(spawn.Stamp, built));
            if (space.SeatAt(point) is not { } seat) continue;
            var outside = Walk.Field(seat, ground, WalkAim.Reach)
                .Where(reached => reached.Value.Blocks == 0 && !rooms.Contains((reached.Key.X, reached.Key.Z))).ToList();
            if (outside.Count == 0)
            {
                faults.Add(SpawnWalksOut.Fails(spawn.Stamp, [(seat.X, seat.Y - 1, seat.Z)]));
                continue;
            }
            if (!rooms.Contains((seat.X, seat.Z))) continue;
            var nearest = outside.Min(reached => reached.Value.Distance);
            var doors = outside.Where(reached => reached.Value.Distance <= nearest + 1).Select(reached => reached.Key).ToList();
            if (doors.All(door => Math.Abs(Heading.Wrap(spawn.Yaw - YawTo(point, new Column(door.X, door.Z)))) > Facing))
                faults.Add(SpawnFacesWayOut.Fails(spawn.Stamp,
                    [(seat.X, seat.Y - 1, seat.Z), .. doors.Select(door => (door.X, door.Y - 1, door.Z))]));
        }
        return faults;
    }

    private static double YawTo(Pt point, Column door) => Heading.YawTo(point.X, point.Z, door.Centre[0], door.Centre[1]);
}
