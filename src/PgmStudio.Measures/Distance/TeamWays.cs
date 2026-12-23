using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>One team's walk from its spawns to a thing it has to reach.</summary>
/// <param name="Team">The team walking.</param>
/// <param name="To">The thing walked to.</param>
/// <param name="Word">The region or piece kind it counts as.</param>
/// <param name="Blocks">The blocks a reading names.</param>
/// <param name="Cost">What the walk costs, or null where there is none.</param>
/// <param name="Cause">A <see cref="WalkCauses"/> word where the walk fails, or null.</param>
/// <param name="Spare">Whether the team scores elsewhere too.</param>
/// <param name="Ends">The places it starts and ends at, or null.</param>
public sealed record TeamWay(string Team, Subject To, string Word, IReadOnlyList<(int X, int Y, int Z)> Blocks,
    WalkCost? Cost, string? Cause, bool Spare = false, (WalkPlace Start, WalkPlace End)? Ends = null);

/// <summary>The walks of each team over the ground open to it.</summary>
public static class TeamWays
{
    /// <summary>What <see cref="Standing.ClosedTo"/> answers for a team.</summary>
    public static IReadOnlyList<Columns> Closed(Space space, string? team) =>
        space.Once($"{nameof(Closed)} {team}", () => space.Standing is { } standing ? standing.ClosedTo(team) : []);

    private static IReadOnlyList<Columns> ClosedCells(Space space, string? team) =>
        space.Ground is not { BlocksPerCell: > 1 } ground ? Closed(space, team)
        : space.Once($"{nameof(ClosedCells)} {team}", () => (IReadOnlyList<Columns>)
            [.. Closed(space, team).Select(area => Columns.Of(area.Select(column => Column.CellHolding(column.X, column.Z, ground.BlocksPerCell))))]);

    /// <summary>Each area closed to <paramref name="team"/> that <paramref name="seat"/> stands in or beside, with the cells next to it.</summary>
    internal static IReadOnlyList<Columns> Round(Space space, string team, WalkPlace seat, Neighbours next = Neighbours.Eight) =>
    [
        .. ClosedCells(space, team).Where(area => !area.IsEmpty && ((Column)seat.Cell).NearestWithin(Space.SeatReach, area.Contains) is not null)
            .Select(area => area.Grown(1, next)),
    ];

    /// <summary>The walked ground without the areas closed to <paramref name="team"/>.</summary>
    public static WalkGround Ground(Space space, string team) => space.Once($"{nameof(TeamWays)} {nameof(Ground)} {team}", () =>
        ClosedCells(space, team) is { } closed && closed.Any(area => !area.IsEmpty)
            ? space.Ground!.Narrowed(place => !closed.Any(area => area.Contains(place.X, place.Z))) : space.Ground!);

    /// <summary>Every team's walk to each goal it plays for and each spawn; a closed one ends at the edge.</summary>
    /// <param name="aim">Which walk is taken.</param>
    public static IReadOnlyList<TeamWay> All(Space space, WalkAim aim) => space.Once($"{nameof(TeamWays)} {aim}", () => (IReadOnlyList<TeamWay>)
        [.. space.Stated.Spawns.Select(spawn => spawn.Team).Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(team => Of(space, team, aim))]);

    /// <summary>The places walked through on <paramref name="way"/>, start first, or null where there is no walk.</summary>
    public static WalkPath? Path(Space space, TeamWay way, WalkAim aim) =>
        way.Ends is var (start, end) ? Walk.Between(start, end, Ground(space, way.Team), aim) : null;

    private static List<TeamWay> Of(Space space, string team, WalkAim aim)
    {
        var ground = Ground(space, team);
        var spawns = space.Stood.Where(thing => thing.Role == PlayRole.Start && Same(thing.Team, team)).ToList();
        var starts = spawns.Select(spawn => (spawn.Subject, spawn.Seat, Field: spawn.Seat is { } seat && ground.Passable.Contains(seat)
            ? Walk.Field(seat, ground, aim == WalkAim.Comfort ? WalkAim.Travel : aim) : [])).ToList();
        var targets = space.Stood.Where(thing => !Same(thing.Team, team) || thing.Role != PlayRole.Start)
            .Where(thing => thing.Role != PlayRole.Score || thing.Team.Length == 0 || Same(thing.Team, team))
            .Concat(space.Deliveries.Where(thing => Same(thing.Team, team))).ToList();

        var kit = SpawnKit.Blocks(space.Stated, space.Standing!.Build).Sum(stack => stack.Amount);
        var ways = targets.Select(target =>
        {
            var reached = starts.Select(start => (start.Seat, At: Arrival(start.Field, target))).Where(way => way.At is not null)
                .OrderBy(way => way.At!.Value.Cost.Blocks).ThenBy(way => way.At!.Value.Cost.Distance).ToList();
            if (reached is not [var best, ..]) return new TeamWay(team, target.Subject, target.Word, target.Blocks, null, Cause(target.Seat));
            var (start, (end, cost)) = (best.Seat!.Value, best.At!.Value);
            if (aim == WalkAim.Comfort) cost = Walk.Between(start, end, ground, aim)!.Cost;
            return new TeamWay(team, target.Subject, target.Word, target.Blocks, Walked(cost) ? cost : null,
                cost.Blocks > kit ? WalkCauses.BeyondTheKit : null, Ends: Walked(cost) ? (start, end) : null);
        }).ToList();
        var stranded = spawns.Zip(starts, (spawn, start) => (spawn, start.Field))
            .Where(entry => targets.Zip(ways).Any(pair => pair.Second.Cost is not null && (Arrival(entry.Field, pair.First) is not { } arrival || !Walked(arrival.Cost))))
            .Select(entry => new TeamWay(team, entry.spawn.Subject, entry.spawn.Word, entry.spawn.Blocks, null, WalkCauses.NoGround));
        return
        [
            .. ways.Zip(targets, (way, target) => way with { Spare = target.Role == PlayRole.Score && WinsWithout(way) }),
            .. stranded,
        ];

        bool WinsWithout(TeamWay way) =>
            space.Stated.KillPoints > 0 || ways.Zip(targets).Any(other => other.First != way && other.Second.Role != PlayRole.Start && other.First.Cost is not null);

        bool Walked(WalkCost cost) => kit > 0 || cost.Blocks == 0;

        (WalkPlace Place, WalkCost Cost)? Arrival(Dictionary<WalkPlace, WalkCost> field, Stood target)
        {
            if (target.Seat is not { } seat) return null;
            if (field.TryGetValue(seat, out var cost)) return (seat, cost);
            if (target.Role == PlayRole.Deliver || (target.Role != PlayRole.Start && !Same(target.Team, team))) return null;
            var edges = Round(space, team, seat);
            return edges.Count == 0 ? null
                : field.Where(reached => edges.Any(edge => edge.Contains(reached.Key.X, reached.Key.Z)))
                    .OrderBy(reached => reached.Value.Blocks).ThenBy(reached => reached.Value.Distance)
                    .Select(reached => ((WalkPlace, WalkCost)?)(reached.Key, reached.Value)).FirstOrDefault();
        }

        string Cause(WalkPlace? seat) => seat is { } at && spawns.Any(spawn => spawn.Seat is { } from
            && space.Once($"{nameof(Cause)} {from}", () => Walk.Field(from, space.Ground!, WalkAim.Reach)).TryGetValue(at, out var cost) && Walked(cost))
                ? WalkCauses.Closed : WalkCauses.NoGround;
    }

    private static bool Same(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
