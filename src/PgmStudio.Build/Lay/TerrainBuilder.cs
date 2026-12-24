using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;

namespace PgmStudio.Build.Lay;

/// <summary>The terrain as it was laid, with the surface a piece stands on.</summary>
/// <param name="World">The world holding it, which every later stage writes into.</param>
/// <param name="Record">The record holding the steps it was laid by.</param>
/// <param name="SurfaceTop">The first air course over each column.</param>
/// <param name="SurfaceByLayer">The first air course over each layer's own span, by layer id.</param>
/// <param name="FloorByLayer">The lowest course of each layer's own span, by layer id.</param>
/// <param name="PieceLayers">The layers that belong to a piece, which are no ground.</param>
public sealed record BuiltTerrain(
    VoxelWorld World,
    WorldProvenance Record,
    IReadOnlyDictionary<Column, int> SurfaceTop,
    IReadOnlyDictionary<string, IReadOnlyDictionary<Column, int>> SurfaceByLayer,
    IReadOnlyDictionary<string, IReadOnlyDictionary<Column, int>> FloorByLayer,
    IReadOnlySet<string>? PieceLayers = null)
{
    private IReadOnlyDictionary<Column, int>? ground;

    /// <summary>The ground a room, a goal, a wall or a spawn rests on: <see cref="SurfaceTop"/> with the pieces taken out.</summary>
    public IReadOnlyDictionary<Column, int> Ground =>
        ground ??= PieceLayers is { Count: > 0 } pieces ? SurfaceExcept(pieces) : SurfaceTop;

    /// <summary>The ground of <paramref name="layer"/>, or <see cref="Ground"/> where it is null or unknown.</summary>
    public IReadOnlyDictionary<Column, int> SurfaceFor(string? layer) =>
        layer is { Length: > 0 } named && SurfaceByLayer.TryGetValue(named, out var tops) ? tops : Ground;

    /// <summary>The first air courses of the layer <paramref name="layer"/> names, which a placement's ground stays under, or null for none.</summary>
    public IReadOnlyDictionary<Column, int>? Under(string? layer) =>
        layer is { Length: > 0 } named && SurfaceByLayer.TryGetValue(named, out var tops) ? tops : null;

    /// <summary>The lowest course of the ground at each cell of <see cref="SurfaceFor"/>.</summary>
    public IReadOnlyDictionary<Column, int> FloorFor(string? layer)
    {
        if (layer is { Length: > 0 } named && FloorByLayer.TryGetValue(named, out var floors)
            && SurfaceByLayer.ContainsKey(named)) return floors;
        return groundFloor ??= GroundFloor();
    }

    private IReadOnlyDictionary<Column, int>? groundFloor;

    private Dictionary<Column, int> GroundFloor()
    {
        var floor = new Dictionary<Column, int>(Ground.Count);
        foreach (var (layer, tops) in SurfaceByLayer)
        {
            if (PieceLayers?.Contains(layer) == true || !FloorByLayer.TryGetValue(layer, out var floors)) continue;
            foreach (var (cell, top) in tops)
                if (Ground.TryGetValue(cell, out var ground) && top == ground && floors.TryGetValue(cell, out var from)
                    && (!floor.TryGetValue(cell, out var known) || from < known))
                    floor[cell] = from;
        }
        return floor;
    }

    /// <summary>The board's surface with <paramref name="layers"/> left out.</summary>
    public IReadOnlyDictionary<Column, int> SurfaceExcept(IReadOnlySet<string> layers)
    {
        if (layers.Count == 0) return SurfaceTop;
        var surface = new Dictionary<Column, int>(SurfaceTop.Count);
        foreach (var (layer, tops) in SurfaceByLayer)
        {
            if (layers.Contains(layer)) continue;
            foreach (var (cell, top) in tops)
                if (!surface.TryGetValue(cell, out var known) || top > known) surface[cell] = top;
        }
        return surface;
    }

    /// <summary>Whether <paramref name="layer"/> is a layer this board has ground on. A placement naming one
    /// it does not is a placement the world cannot seat where it was asked to.</summary>
    public bool Knows(string? layer) => layer is not { Length: > 0 } || SurfaceByLayer.ContainsKey(layer);
}

/// <summary>Lays solid runs as terrain: stone over a bedrock floor, each piece by its own steps (<see cref="GroundOperations"/>).</summary>
public static class TerrainBuilder
{
    /// <summary>The terrain <paramref name="columns"/> state, the layers of <paramref name="propLayers"/> kept out of its ground.</summary>
    public static BuiltTerrain Build(IEnumerable<ColumnSegment> columns, IReadOnlySet<string>? propLayers = null)
    {
        var runs = columns as IReadOnlyCollection<ColumnSegment> ?? [.. columns];
        var (world, log) = (new VoxelWorld(), new WorldProvenance());
        GroundOperations.Lay(world, log, GroundPieces.Split(runs, [], []));
        return Read(world, log, runs, propLayers);
    }

    /// <summary>Per layer of <paramref name="layers"/> and cell, the floor and exclusive top of every run it drew there.</summary>
    public static Dictionary<(string Layer, int X, int Z), List<(int Floor, int Top)>> SpansOf(
        IEnumerable<ColumnSegment> columns, IReadOnlySet<string> layers)
    {
        var spans = new Dictionary<(string Layer, int X, int Z), List<(int Floor, int Top)>>();
        foreach (var segment in columns)
        {
            if (!layers.Contains(segment.Layer)) continue;
            var key = (segment.Layer, segment.X, segment.Z);
            if (!spans.TryGetValue(key, out var at)) spans[key] = at = [];
            at.Add((segment.YFloor, segment.YTop));
        }
        return spans;
    }

    /// <summary>The surfaces of the ground <paramref name="log"/> holds, with a run cut away whole kept at its stated height.</summary>
    /// <param name="world">The world it is laid in.</param>
    /// <param name="log">The log of its steps.</param>
    /// <param name="columns">Which courses each layer drew.</param>
    /// <param name="propLayers">The layers kept out of the ground.</param>
    public static BuiltTerrain Read(VoxelWorld world, WorldProvenance log, IEnumerable<ColumnSegment> columns, IReadOnlySet<string>? propLayers)
    {
        var surface = new Dictionary<Column, int>();
        var byLayer = new Dictionary<string, Dictionary<Column, int>>();
        var floorOf = new Dictionary<string, Dictionary<Column, int>>();

        foreach (var run in columns)
        {
            var drawn = CourseSet.Span(run.YFloor, run.YTop - 1);
            var held = log.StackAt(run.X, run.Z).Aggregate(default(CourseSet), (all, piece) => all.Union(piece.Courses.Intersect(drawn)));
            var (floor, top) = held.IsEmpty ? (Math.Clamp(run.YFloor, 0, VoxelWorld.MaxHeight), SurfaceOver(run.YTop)) : (held.Lowest, held.Highest + 1);
            Raise(surface, run.Cell, top);

            if (!byLayer.TryGetValue(run.Layer, out var tops)) byLayer[run.Layer] = tops = [];
            Raise(tops, run.Cell, top);

            if (!floorOf.TryGetValue(run.Layer, out var floors)) floorOf[run.Layer] = floors = [];
            if (!floors.TryGetValue(run.Cell, out var known) || floor < known) floors[run.Cell] = floor;
        }

        return new BuiltTerrain(world, log, surface,
            byLayer.ToDictionary(entry => entry.Key,
                                 entry => (IReadOnlyDictionary<Column, int>)entry.Value),
            floorOf.ToDictionary(entry => entry.Key,
                                 entry => (IReadOnlyDictionary<Column, int>)entry.Value),
            propLayers);
    }

    /// <summary>The first air course over each column of <paramref name="columns"/>, with no world laid.</summary>
    public static IReadOnlyDictionary<Column, int> SurfaceTops(IEnumerable<ColumnSegment> columns)
    {
        var surface = new Dictionary<Column, int>();
        foreach (var segment in columns) Raise(surface, segment.Cell, SurfaceOver(segment.YTop));
        return surface;
    }

    /// <summary>The first air course over a run ending at the exclusive top <paramref name="yTop"/>, inside the world.</summary>
    public static int SurfaceOver(int yTop) => Math.Clamp(yTop, 1, VoxelWorld.MaxHeight);

    private static void Raise(Dictionary<Column, int> surface, Column cell, int top)
    {
        if (!surface.TryGetValue(cell, out var known) || top > known) surface[cell] = top;
    }
}
