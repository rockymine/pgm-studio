using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;
using PgmStudio.Build.Sketch;
namespace PgmStudio.Build.Stamping;

/// <summary>The terrain as it was laid, with the surface a thing stands on.</summary>
/// <param name="World">The world holding it, which every later stage writes into.</param>
/// <param name="Record">The record holding the steps it was laid by.</param>
/// <param name="SurfaceTop">The first air course over each column.</param>
/// <param name="SurfaceByLayer">The first air course over each layer's own span, by layer id.</param>
/// <param name="FloorByLayer">The lowest course of each layer's own span, by layer id.</param>
/// <param name="ThingLayers">The layers that belong to a thing, which are no ground.</param>
public sealed record BuiltTerrain(
    VoxelWorld World,
    WorldProvenance Record,
    IReadOnlyDictionary<(int X, int Z), int> SurfaceTop,
    IReadOnlyDictionary<string, IReadOnlyDictionary<(int X, int Z), int>> SurfaceByLayer,
    IReadOnlyDictionary<string, IReadOnlyDictionary<(int X, int Z), int>> FloorByLayer,
    IReadOnlySet<string>? ThingLayers = null)
{
    private IReadOnlyDictionary<(int X, int Z), int>? ground;

    /// <summary><b>Where the ground is</b> — <see cref="SurfaceTop"/> with the things taken out, and the
    /// one answer everything that RESTS on the board reads: a room's floor, a goal's box and the plate under
    /// it, a wall, a build-region marker, the world spawn.
    ///
    /// <para><see cref="SurfaceTop"/> answers a different question — the highest thing standing at a cell —
    /// and that is not a place to stand: a cloud drawn at y78 over a car park is the top of every column under it,
    /// so a goal reading it would stand on the cloud, eighty-three blocks up. Read it for the cells it covers; read this for a height.</para></summary>
    public IReadOnlyDictionary<(int X, int Z), int> Ground =>
        ground ??= ThingLayers is { Count: > 0 } things ? SurfaceExcept(things) : SurfaceTop;

    /// <summary>The ground a thing placed on <paramref name="layer"/> stands on: that layer's own surfaces,
    /// or — for a placement naming no layer, and for one naming a layer this board does not have —
    /// <see cref="Ground"/>. Naming the layer is how a monument sits in a hall instead of on the deck roofing
    /// it; naming none takes the board's ground, which is where everything already authored goes.</summary>
    public IReadOnlyDictionary<(int X, int Z), int> SurfaceFor(string? layer) =>
        layer is { Length: > 0 } named && SurfaceByLayer.TryGetValue(named, out var tops) ? tops : Ground;

    /// <summary>The first air courses of the layer <paramref name="layer"/> names, which a placement's ground stays under, or null for none.</summary>
    public IReadOnlyDictionary<(int X, int Z), int>? Under(string? layer) =>
        layer is { Length: > 0 } named && SurfaceByLayer.TryGetValue(named, out var tops) ? tops : null;

    /// <summary>The floor of the ground a thing placed on <paramref name="layer"/> stands on, per cell of
    /// <see cref="SurfaceFor"/>: the lowest course of that layer's runs, or — for no layer, or one this board does
    /// not have — of the layer whose top is <see cref="Ground"/> there. A wall rises from it, so one stood on
    /// ground over a hall's roof starts on the roof instead of filling the hall.</summary>
    public IReadOnlyDictionary<(int X, int Z), int> FloorFor(string? layer)
    {
        if (layer is { Length: > 0 } named && FloorByLayer.TryGetValue(named, out var floors)
            && SurfaceByLayer.ContainsKey(named)) return floors;
        return groundFloor ??= GroundFloor();
    }

    private IReadOnlyDictionary<(int X, int Z), int>? groundFloor;

    private Dictionary<(int X, int Z), int> GroundFloor()
    {
        var floor = new Dictionary<(int X, int Z), int>(Ground.Count);
        foreach (var (layer, tops) in SurfaceByLayer)
        {
            if (ThingLayers?.Contains(layer) == true || !FloorByLayer.TryGetValue(layer, out var floors)) continue;
            foreach (var (cell, top) in tops)
                if (Ground.TryGetValue(cell, out var ground) && top == ground && floors.TryGetValue(cell, out var from)
                    && (!floor.TryGetValue(cell, out var known) || from < known))
                    floor[cell] = from;
        }
        return floor;
    }

    /// <summary>The board's surface with <paramref name="layers"/> taken out of the read — the tops of
    /// everything else, cell by cell. A thing is not ground: a balloon flying thirty blocks over a field
    /// is the highest thing standing at those cells and therefore <see cref="SurfaceTop"/>'s answer for them,
    /// which puts the ground under it out of reach of every pass that decorates terrain. Naming the prop
    /// layers here is what leaves that ground readable.</summary>
    public IReadOnlyDictionary<(int X, int Z), int> SurfaceExcept(IReadOnlySet<string> layers)
    {
        if (layers.Count == 0) return SurfaceTop;
        var surface = new Dictionary<(int X, int Z), int>(SurfaceTop.Count);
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

/// <summary>Lays solid runs as terrain: stone over a bedrock floor, each piece by its own step (<see cref="GroundSteps"/>).</summary>
public static class TerrainBuilder
{
    /// <summary>The terrain <paramref name="columns"/> state, the layers of <paramref name="propLayers"/> kept out of its ground.</summary>
    public static BuiltTerrain Build(IEnumerable<ColumnSegment> columns, IReadOnlySet<string>? propLayers = null)
    {
        var runs = columns as IReadOnlyCollection<ColumnSegment> ?? [.. columns];
        var terrain = Read(runs, propLayers);
        GroundSteps.Lay(terrain, runs, [], []);
        return terrain;
    }

    /// <summary>The terrain <paramref name="columns"/> state, laid move by move, the layers of <paramref name="things"/> kept out of its ground.</summary>
    public static BuiltTerrain Build(IReadOnlyCollection<ColumnSegment> columns, IReadOnlyList<GroundMove> moves, IReadOnlyList<BoardThing> things)
    {
        var terrain = Read(columns, things.SelectMany(thing => thing.Layers).ToHashSet(StringComparer.Ordinal));
        GroundSteps.Lay(terrain, columns, moves, things);
        return terrain;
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

    private static BuiltTerrain Read(IEnumerable<ColumnSegment> columns, IReadOnlySet<string>? propLayers)
    {
        var surface = new Dictionary<(int X, int Z), int>();
        var byLayer = new Dictionary<string, Dictionary<(int X, int Z), int>>();
        var floorOf = new Dictionary<string, Dictionary<(int X, int Z), int>>();

        foreach (var (x, z, yFloor, yTop, layer) in columns)
        {
            AddSurface(surface, x, z, yTop);

            if (!byLayer.TryGetValue(layer, out var tops)) byLayer[layer] = tops = [];
            AddSurface(tops, x, z, yTop);

            if (!floorOf.TryGetValue(layer, out var floors)) floorOf[layer] = floors = [];
            var start = Math.Clamp(yFloor, 0, VoxelWorld.MaxHeight);
            if (!floors.TryGetValue((x, z), out var known) || start < known) floors[(x, z)] = start;
        }

        return new BuiltTerrain(new VoxelWorld(), new WorldProvenance(), surface,
            byLayer.ToDictionary(entry => entry.Key,
                                 entry => (IReadOnlyDictionary<(int X, int Z), int>)entry.Value),
            floorOf.ToDictionary(entry => entry.Key,
                                 entry => (IReadOnlyDictionary<(int X, int Z), int>)entry.Value),
            propLayers);
    }

    /// <summary>The first air course over each column of <paramref name="columns"/>, with no world laid.</summary>
    public static IReadOnlyDictionary<(int X, int Z), int> SurfaceTops(IEnumerable<ColumnSegment> columns)
    {
        var surface = new Dictionary<(int X, int Z), int>();
        foreach (var segment in columns) AddSurface(surface, segment.X, segment.Z, segment.YTop);
        return surface;
    }

    private static void AddSurface(Dictionary<(int X, int Z), int> surface, int x, int z, int yTop)
    {
        var top = Math.Clamp(yTop, 1, VoxelWorld.MaxHeight);
        if (!surface.TryGetValue((x, z), out var cur) || top > cur) surface[(x, z)] = top;
    }
}
