using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>The ground the ways over a board cover, with every detour of up to <see cref="Walk.Detour"/> blocks.</summary>
public static class WayGround
{
    /// <summary>How far round a spawn or goal the ground counts as used, in blocks.</summary>
    public const int UsedRound = 10;

    /// <summary>The ground on no way between two spawns or goals, beside all of it, or null without a goal.</summary>
    public static (Columns Off, int Ground)? Off(Space space)
    {
        if (space.Ground is not { } ground || RegionCount.Of(space, BoardRegions.Island) is not { Count: > 0 } islands) return null;
        var things = Seated.All(space);
        if (things.All(thing => thing.Role != PlayRole.Goal)) return null;

        var fields = things.Select(thing => thing.Seat).Distinct().Select(seat => (Seat: seat, Costs: Walk.Field(seat, ground))).ToList();
        var used = fields.SelectMany((from, index) => fields.Skip(index + 1).SelectMany(to => Walk.Corridor(from.Costs, to.Costs, to.Seat, Walk.Detour)))
            .Select(place => (Column)place.Cell).ToHashSet();
        var reach = UsedRound / ground.BlocksPerCell;
        bool Used(Column cell) => used.Contains(cell) || fields.Any(field => cell.StepsTo(field.Seat.Cell) <= reach);

        var all = islands.Aggregate(Columns.Empty, (land, island) => land.Union(island.Columns));
        return (Columns.Of(all.Where(column => !Used(Column.CellHolding(column.X, column.Z, ground.BlocksPerCell)))), all.Count);
    }

    /// <summary>For each authored <paramref name="word"/>, the cells of the defenders' way, and those the attackers walk too.</summary>
    public static IReadOnlyList<(Seated Goal, Columns Defence, Columns Shared)>? Shared(Space space, string word)
    {
        if (space.Board is null || space.Ground is not { } ground) return null;
        var middle = (RegionCount.Of(space, BoardRegions.MiddleZone) ?? []).SelectMany(region => region.Columns)
            .Select(column => ((int, int))Column.CellHolding(column.X, column.Z, ground.BlocksPerCell)).ToHashSet();
        var starts = Seated.All(space).Where(thing => thing.Role == PlayRole.Start).ToList();

        var shared = new List<(Seated, Columns, Columns)>();
        foreach (var goal in Seated.All(space).Where(thing => thing.Word == word && thing.Image == 0))
        {
            var home = TeamWays.Ground(space, goal.Team).Narrowed(place => !middle.Contains(place.Cell));
            var doors = TeamWays.Round(space, goal.Team, goal.Seat, Neighbours.Four);
            var defence = Ribbon(home, starts.Where(start => start.Of(goal.Team)), place => place == goal.Seat || doors.Any(door => door.Contains(place.X, place.Z)));
            var attack = starts.Where(start => !start.Of(goal.Team)).GroupBy(start => start.Team)
                .Select(team => Ribbon(TeamWays.Ground(space, team.Key), team, place => place == goal.Seat))
                .OfType<(int Blocks, Columns Cells)>().OrderBy(way => way.Blocks).Select(way => way.Cells).FirstOrDefault();
            if (defence is var (_, cells) && attack is not null) shared.Add((goal, cells, cells.Intersect(attack)));
        }
        return shared;
    }

    private static (int Blocks, Columns Cells)? Ribbon(WalkGround ground, IEnumerable<Seated> starts, Func<WalkPlace, bool> arrives)
    {
        var nearest = starts.Where(start => ground.Passable.Contains(start.Seat)).Select(start => Walk.Field(start.Seat, ground))
            .SelectMany(field => field.Where(reached => arrives(reached.Key)).OrderBy(reached => reached.Value.Distance).Take(1).Select(reached => (Field: field, End: reached)))
            .OrderBy(way => way.End.Value.Distance).ToList();
        return nearest is not [var (field, end), ..] ? null
            : (end.Value.Distance, Columns.Of(Walk.Corridor(field, Walk.Field(end.Key, ground), end.Key, Walk.Detour).Select(place => (Column)place.Cell)));
    }
}
