using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Render;

/// <summary>Which ground of a built board joins up on foot, or over void the map opens to bridging.</summary>
public static class GroundReach
{
    /// <summary>One place a player spawns at or plays for.</summary>
    public sealed record Marker(BlockCuboid Box, string Label);

    /// <summary>One patch of standing ground no player can get to: its box, its lowest standing course and why.</summary>
    public sealed record Stranded(int Cells, int MinX, int MinZ, int MaxX, int MaxZ, int Floor, string Reason);

    public sealed record Result(int ComponentCount,
        int NavigableCount, int BridgeableCount,
        IReadOnlyList<Stranded> OutOfReach)
    {
        /// <summary>The largest stretch of ground that joins up, then every other, then the ground with no room to stand.</summary>
        public required IReadOnlyList<IReadOnlyCollection<(int X, int Z)>> Stretches { get; init; }

        /// <summary>The columns over the void that players may bridge.</summary>
        public required IReadOnlySet<(int X, int Z)> Bridged { get; init; }

        /// <summary>The spawns and goals that stand on another stretch than the largest.</summary>
        public required IReadOnlyList<Marker> CutOff { get; init; }
    }

    private static List<Stranded> Unreached(
        IReadOnlyList<Columns> components, int main,
        Dictionary<(int X, int Z), int> labelOf, IReadOnlyList<Marker> markers,
        IReadOnlySet<(int X, int Z)> bridged, IReadOnlyDictionary<(int X, int Z), int> standing,
        int? maxBuildHeight)
    {
        var navigableCells = new HashSet<(int X, int Z)>(labelOf.Keys);
        var marked = new HashSet<int>();
        foreach (var marker in markers)
        {
            var centre = marker.Box.Footprint.Centre;
            var component = ComponentNear(navigableCells, labelOf, centre);
            if (component >= 0) marked.Add(component);
        }

        var found = new List<Stranded>();
        for (var index = 0; index < components.Count; index++)
        {
            if (index == main || marked.Contains(index)) continue;
            var cells = components[index];
            var standingCells = cells.Where(cell => standing.ContainsKey(cell)).ToList();
            if (standingCells.Count == 0) continue;

            var floor = standingCells.Min(cell => standing[cell]);
            var reason = maxBuildHeight is { } ceiling && floor > ceiling ? "above-ceiling"
                : cells.Any(cell => bridged.Contains(cell)) ? null
                : "no-build-zone";
            if (reason is null) continue;

            var patch = Columns.Of(standingCells).Bounds;
            found.Add(new Stranded(standingCells.Count, patch.MinX, patch.MinZ, patch.LastX, patch.LastZ, floor, reason));
        }
        return [.. found.OrderByDescending(patch => patch.Cells)];
    }

    /// <summary>Which ground joins up, <paramref name="bridgeable"/> naming the void open to bridging; null without ground.</summary>
    public static Result? Read(IEnumerable<AnvilRegion.Chunk> chunks, IReadOnlyList<Marker> markers,
        IReadOnlySet<(int X, int Z)>? bridgeable = null, int? maxBuildHeight = null)
    {
        var ground = new Dictionary<(int X, int Z), int?>();
        foreach (var chunk in chunks) Scan(chunk, ground);
        if (ground.Count == 0) return null;

        var bridged = (bridgeable ?? new HashSet<(int X, int Z)>()).Where(cell => !ground.ContainsKey(cell)).ToHashSet();

        var navigable = ground.Where(entry => entry.Value is not null).Select(entry => entry.Key).Concat(bridged).ToList();

        var standing = ground.Where(entry => entry.Value is not null)
                             .ToDictionary(entry => entry.Key, entry => entry.Value!.Value);
        bool Joins((int X, int Z) here, (int X, int Z) there) =>
            !standing.TryGetValue(here, out var a) || !standing.TryGetValue(there, out var b)
            || Math.Abs(a - b) <= Step.MaxSlope;

        var components = Columns.Of(navigable.Select(cell => (Column)cell)).Components(joins: (here, beside) => Joins(here, beside));
        var labelOf = new Dictionary<(int X, int Z), int>();
        for (var index = 0; index < components.Count; index++)
            foreach (var cell in components[index]) labelOf[cell] = index;

        var main = components.Count == 0 ? -1
            : Enumerable.Range(0, components.Count).OrderByDescending(index => components[index].Count).First();

        var navigableCells = new HashSet<(int X, int Z)>(labelOf.Keys);
        var cutOff = new List<Marker>();
        foreach (var marker in markers)
        {
            var centre = marker.Box.Footprint.Centre;
            var component = ComponentNear(navigableCells, labelOf, centre);
            if (component != main) cutOff.Add(marker);
        }

        return new Result(components.Count, navigable.Count, bridged.Count,
                          Unreached(components, main, labelOf, markers, bridged, standing, maxBuildHeight))
        {
            Stretches =
            [
                [.. standing.Keys.Where(cell => labelOf[cell] == main)],
                [.. standing.Keys.Where(cell => labelOf[cell] != main)],
                [.. ground.Where(entry => entry.Value is null).Select(entry => entry.Key)],
            ],
            Bridged = bridged,
            CutOff = cutOff,
        };
    }

    private static int ComponentNear(IReadOnlySet<(int X, int Z)> navigableCells, Dictionary<(int X, int Z), int> labelOf,
        (int X, int Z) at, int snap = 6) =>
        ((Column)at).NearestWithin(snap, near => navigableCells.Contains(near)) is { } cell ? labelOf[cell] : -1;

    private static bool Clear(ushort[] ids, int col, int from)
    {
        for (var y = from; y < from + Walk.Headroom; y++)
        {
            if (Blocks.InTheWay(ids[(y << 8) | col])) return false;
        }
        return true;
    }

    private static void Scan(AnvilRegion.Chunk chunk, Dictionary<(int X, int Z), int?> ground)
    {
        var ids = new ushort[256 * 256];
        foreach (var section in AnvilRegion.Sections(chunk))
        {
            var yStart = section.SectionY * 16;
            if (yStart is < 0 or >= 256) continue;
            Array.Copy(section.Ids, 0, ids, yStart * 256, 4096);
        }

        for (var lz = 0; lz < 16; lz++)
            for (var lx = 0; lx < 16; lx++)
            {
                var col = (lz << 4) | lx;
                var cell = (chunk.ChunkX * 16 + lx, chunk.ChunkZ * 16 + lz);
                var solid = false;

                for (var y = 0; y + Walk.Headroom < VoxelWorld.MaxHeight; y++)
                {
                    var id = ids[(y << 8) | col];
                    if (id == 0 || Blocks.Is(id, BlockTag.Liquid | BlockTag.OnGround)) continue;
                    solid = true;
                    if (!Clear(ids, col, y + 1)) continue;
                    ground[cell] = y + 1;
                    solid = false;
                    break;
                }
                if (solid) ground[cell] = null;
            }
    }
}
