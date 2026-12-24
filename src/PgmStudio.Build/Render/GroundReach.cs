using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Render;

/// <summary>What the walk from the spawns says of the ground of a built board: walked on foot, reached with blocks, or not at all.</summary>
public static class GroundReach
{
    /// <summary>One place a player spawns at or plays for.</summary>
    public sealed record Marker(BlockCuboid Box, string Label);

    /// <summary>Joined places not walked to on foot.</summary>
    /// <param name="Cells">How many places.</param>
    /// <param name="Bounds">The rectangle they lie in.</param>
    /// <param name="Floor">The lowest course stood on.</param>
    /// <param name="Blocks">The fewest blocks placed to reach it, or null where never reached.</param>
    /// <param name="Reason">Why it is not reached or built up to, or null.</param>
    public sealed record Patch(int Cells, ColumnRect Bounds, int Floor, int? Blocks, string? Reason);

    /// <summary>The places to stand of a board by how a player gets to them.</summary>
    /// <param name="OnFoot">How many are walked to without placing a block.</param>
    /// <param name="WithBlocks">How many are reached by placing blocks.</param>
    /// <param name="NotAtAll">How many are never reached.</param>
    public sealed record Result(int OnFoot, int WithBlocks, int NotAtAll)
    {
        /// <summary>The patches never reached, largest first, those a spawn or goal stands on left out.</summary>
        public required IReadOnlyList<Patch> Unreached { get; init; }

        /// <summary>The patches never reached that a spawn or goal stands on, with the labels of those.</summary>
        public required IReadOnlyList<(Patch Patch, IReadOnlyList<string> Labels)> Held { get; init; }

        /// <summary>The patches reached with blocks, largest first.</summary>
        public required IReadOnlyList<Patch> Built { get; init; }

        /// <summary>The fewest blocks placed to stand in each column, null where no place of it is reached.</summary>
        public required IReadOnlyDictionary<Column, int?> Columns { get; init; }

        /// <summary>The columns of ground with no room to stand.</summary>
        public required IReadOnlyCollection<Column> NoRoom { get; init; }

        /// <summary>The columns over the void that players may bridge.</summary>
        public required IReadOnlyCollection<Column> Bridged { get; init; }

        /// <summary>The spawns and goals no walk reaches.</summary>
        public required IReadOnlyList<Marker> CutOff { get; init; }
    }

    /// <summary>The ground by what <see cref="Space.Reached"/> says of it, or null where no spawn stands on ground.</summary>
    public static Result? Read(Space space, IReadOnlyList<Marker> markers, int? maxBuildHeight = null)
    {
        if (space is not { Ground: { } ground, World: { } world, Reached: { Count: > 0 } reached }) return null;

        var seats = markers.Select(marker => (Marker: marker, Seat: Walk.SeatBy(marker.Box, ground))).ToList();
        var patches = Patches(ground, reached);
        var never = patches.Where(patch => BlocksTo(patch.First()) is null).ToLookup(patch => Labels(patch).Count > 0);
        var stood = ground.Ground.Select(place => (Column)place.Cell).ToHashSet();

        return new Result(ground.Ground.Count(place => BlocksTo(place) == 0), ground.Ground.Count(place => BlocksTo(place) > 0),
            ground.Ground.Count(place => BlocksTo(place) is null))
        {
            Unreached = Largest(never[false]),
            Held = [.. never[true].OrderByDescending(patch => patch.Count).Select(patch => (Largest([patch]).Single(), Labels(patch)))],
            Built = Largest(patches.Where(patch => BlocksTo(patch.First()) is not null)),
            Columns = ground.Ground.GroupBy(place => (Column)place.Cell).ToDictionary(column => column.Key, column => column.Min(BlocksTo)),
            NoRoom = [.. WorldColumns.Of(world).Where(column => !stood.Contains((column.X, column.Z))
                && column.Runs.Any(run => !Blocks.Is(run.BlockId, BlockTag.Liquid | BlockTag.OnGround))).Select(column => new Column(column.X, column.Z))],
            Bridged = [.. ground.Bridgeable.Select(place => (Column)place.Cell).Where(cell => !stood.Contains(cell)).Distinct()],
            CutOff = [.. seats.Where(marker => marker.Seat is not { } seat || BlocksTo(seat) is null).Select(marker => marker.Marker)],
        };

        int? BlocksTo(WalkPlace place) => reached.TryGetValue(place, out var blocks) ? blocks : null;

        IReadOnlyList<string> Labels(IReadOnlySet<WalkPlace> patch) =>
            [.. seats.Where(marker => marker.Seat is { } seat && patch.Contains(seat)).Select(marker => marker.Marker.Label).Distinct()];

        List<Patch> Largest(IEnumerable<IReadOnlySet<WalkPlace>> found) => [.. found.Select(patch =>
        {
            var (floor, blocks) = (patch.Min(place => place.Y), patch.Min(BlocksTo));
            return new Patch(patch.Count, ColumnRect.Around(patch.Select(place => (Column)place.Cell)), floor, blocks,
                floor > maxBuildHeight ? "above-ceiling" : blocks is null ? "no-build-zone" : null);
        }).OrderByDescending(patch => patch.Cells).ThenBy(patch => patch.Bounds.MinX).ThenBy(patch => patch.Bounds.MinZ).ThenBy(patch => patch.Floor)];
    }

    private static List<IReadOnlySet<WalkPlace>> Patches(WalkGround ground, IReadOnlyDictionary<WalkPlace, int> reached)
    {
        var left = ground.Ground.Where(place => reached.GetValueOrDefault(place, -1) != 0).ToHashSet();
        var patches = new List<IReadOnlySet<WalkPlace>>();
        while (left.Count > 0)
        {
            var start = left.First();
            var patch = Walk.Reached(start, ground, Step.MaxWalk, Step.MaxWalk,
                place => left.Contains(place) && reached.ContainsKey(place) == reached.ContainsKey(start));
            left.ExceptWith(patch);
            patches.Add(patch);
        }
        return patches;
    }
}
