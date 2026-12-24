using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>The ways between the spawns and goals of a board, and their ground.</summary>
/// <param name="Land">The ground of the board.</param>
/// <param name="Walked">The ground the ways run over.</param>
/// <param name="Places">Each spawn and goal, one to a seat.</param>
/// <param name="Ends">The two ends of each way that was found.</param>
/// <param name="Covering">How many ways cover each cell of the walked ground.</param>
/// <param name="Dressed">The columns a path is painted on, or that a tree, boulder, house or object covers.</param>
public sealed record GroundWays(Columns Land, WalkGround Walked, IReadOnlyList<Seated> Places,
    IReadOnlyList<(WalkPlace From, WalkPlace To)> Ends, IReadOnlyDictionary<Column, int> Covering, Columns Dressed)
{
    /// <summary>Whether a way covers <paramref name="cell"/> or a spawn or goal stands near it.</summary>
    public bool Uses(Column cell) => Covering.ContainsKey(cell) || Places.Any(place => cell.StepsTo(place.Seat.Cell) <= WayGround.UsedRound / Walked.BlocksPerCell);

    /// <summary>The ground on no way that nothing is placed on.</summary>
    public Columns Off => Columns.Of(Land.Except(Dressed).Where(column => !Uses(Column.CellHolding(column.X, column.Z, Walked.BlocksPerCell))));
}

/// <summary>The ground the ways over a board cover, with every detour of up to <see cref="Walk.Detour"/> blocks.</summary>
public static class WayGround
{
    /// <summary>How far round a spawn or goal the ground counts as used, in blocks.</summary>
    public const int UsedRound = 10;

    /// <summary>The ways between every two spawns and goals of a board, or null without walked ground or land.</summary>
    public static GroundWays? Between(Space space) =>
        space.Ground is not { } ground || RegionCount.Land(space) is not { IsEmpty: false } land ? null
        : space.Once(nameof(WayGround), () =>
        {
            var places = Seated.All(space).DistinctBy(place => place.Seat).ToList();
            var fields = places.Select(place => (place.Seat, Costs: Walk.Field(place.Seat, ground))).ToList();
            var ways = fields.SelectMany((from, index) => fields.Skip(index + 1).Select(to => (from: from.Seat, to: to.Seat, Covered: Walk.Corridor(from.Costs, to.Costs, to.Seat, Walk.Detour))))
                .Where(way => way.Covered.Count > 0).ToList();
            var covering = ways.SelectMany(way => way.Covered.Select(place => (Column)place.Cell).Distinct()).CountBy(cell => cell).ToDictionary();
            return new GroundWays(land, ground, places, [.. ways.Select(way => (way.from, way.to))], covering,
                space.Layout?.Dressed ?? Subject.Dressed(space.Record));
        });

    /// <summary>The ground on no way that nothing is placed on, beside all of it, or null without a goal.</summary>
    public static (Columns Off, int Ground)? Off(Space space) =>
        Between(space) is { } ways && ways.Places.Any(place => place.Role != PlayRole.Start) ? (ways.Off, ways.Land.Count) : null;

    /// <summary>The three largest patches of <paramref name="columns"/> in words, each with its count, its box and where it is widest.</summary>
    public static string Patches(Columns columns)
    {
        var (patches, _) = columns.Stretches(1);
        if (patches.Count == 1) return $"all in one patch, widest round {Widest(patches[0])}";
        var most = patches.Take(3).Select(patch => $"{Wording.Count(patch.Count, "column")} from ({patch.Bounds.MinX}, {patch.Bounds.MinZ}) to ({patch.Bounds.LastX}, {patch.Bounds.LastZ}), widest round {Widest(patch)}");
        return $"the largest of {patches.Count} patches: {string.Join("; ", most)}";

        static string Widest(Columns patch)
        {
            var grid = patch.Bounds.Grown(1);
            var (at, _) = grid.Cells().Zip(DistanceTransform.ToNearest(grid, cell => !patch.Contains(cell))).MaxBy(cell => cell.Second);
            return $"({at.X}, {at.Z})";
        }
    }

    /// <summary>For each authored <paramref name="word"/>, the cells of the defenders' way, and those the attackers walk too.</summary>
    public static IReadOnlyList<(Seated Goal, Columns Defence, Columns Shared)>? Shared(Space space, string word)
    {
        if (space.Board is null || space.Ground is not { } ground) return null;
        var middle = (RegionCount.Of(space, BoardRegions.MiddleZone) ?? []).SelectMany(region => region.Columns)
            .Select(column => (Column)Column.CellHolding(column.X, column.Z, ground.BlocksPerCell)).ToHashSet();
        var starts = Seated.All(space).Where(place => place.Role == PlayRole.Start).ToList();

        var shared = new List<(Seated, Columns, Columns)>();
        foreach (var goal in Seated.All(space).Where(place => place.Word == word && place.Image == 0))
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
