using PgmStudio.Geom;

namespace PgmStudio.Render.Debug;

/// <summary>A rectangle of block columns, outlined and tinted.</summary>
/// <param name="Blocks">The blocks it covers.</param>
/// <param name="Label">The text drawn on it.</param>
/// <param name="Color">Its outline and tint.</param>
/// <param name="Filled">Whether it is tinted as well as outlined.</param>
/// <param name="Kind">Its legend kind, null to name it by its label.</param>
public sealed record DebugRegion(ColumnRect Blocks, string Label, string Color, bool Filled, string? Kind = null);

/// <summary>A route drawn through the middles of its blocks: a walk, a sight line, a stroke.</summary>
/// <param name="Blocks">The blocks the route visits, in order.</param>
/// <param name="Label">What the route is, for the legend.</param>
/// <param name="Color">The route's colour.</param>
/// <param name="Dashed">Draw it dashed.</param>
/// <param name="Roofed">Where given, whether the route is under a roof at each block; those segments are thicker.</param>
/// <param name="SegmentColors">Where given, the colour of the segment that ends at each block, so one route can
/// turn from red to green where a goal comes into sight. A missing or short list falls back to
/// <paramref name="Color"/>.</param>
public sealed record DebugPath(IReadOnlyList<(int X, int Z)> Blocks, string Label, string Color, bool Dashed,
    IReadOnlyList<bool>? Roofed, IReadOnlyList<string>? SegmentColors = null);

/// <summary>A set of block columns in one colour.</summary>
/// <param name="Blocks">The columns.</param>
/// <param name="Label">What they are, for the legend.</param>
/// <param name="Color">Their colour.</param>
/// <param name="Opacity">How strongly the colour covers what is under it.</param>
/// <param name="Ground">Whether it colours the ground itself.</param>
public sealed record DebugColumns(IReadOnlyCollection<(int X, int Z)> Blocks, string Label, string Color, double Opacity, bool Ground = false);

/// <summary>A single block marked with a shape and a label: a monument, a seat, a spawn point.</summary>
public sealed record DebugMark(int X, int Z, string Label, string Color, DebugMarkShape Shape);

public enum DebugMarkShape { Dot, Square, Ring }

/// <summary>The plane a board is drawn in: the ground from above, or an upright cut whose second coordinate is the height.</summary>
public enum DebugPlane
{
    /// <summary>Looking down: x across, z down the page.</summary>
    Plan,

    /// <summary>A cut at one z: x across, y up the page.</summary>
    CutAlongX,

    /// <summary>A cut at one x: z across, y up the page.</summary>
    CutAlongZ,
}

/// <summary>Block edges drawn as lines on the boundary between the two columns of each: the outline of a shape, the
/// seams where two shapes meet. Edges that run on in one line are drawn as one stroke.</summary>
/// <param name="Edges">The edges, each between a column and the column beside it.</param>
/// <param name="Label">The legend's name for this kind of edge, shared by every set of it.</param>
/// <param name="Color">The lines' colour.</param>
/// <param name="Dashed">Draw them dashed.</param>
/// <param name="Tag">Text drawn at the north-west end of the edges, such as the id of the shape they outline.</param>
public sealed record DebugEdges(IReadOnlyList<BlockEdge> Edges, string Label, string Color, bool Dashed, string Tag = "");

/// <summary>A measured distance drawn as an arrow between two points on the ground, labelled in blocks.
/// Both ends are block columns and are drawn at the middle of their block.</summary>
public sealed record DebugDistance((int X, int Z) From, (int X, int Z) To, string Label, string Color);

/// <summary>One debug picture as data, in blocks: ground heights or tones, in plan or cut, roofs, and the overlays a rule judges.</summary>
public sealed class DebugBoard
{
    private readonly List<(string Color, string Text)> keys = [];
    private readonly List<DebugColumns> columnSets = [];
    private readonly List<DebugRegion> regions = [];
    private readonly List<DebugPath> paths = [];
    private readonly List<DebugMark> marks = [];
    private readonly List<DebugDistance> distances = [];
    private readonly List<DebugEdges> edgeSets = [];

    /// <summary>The ground top of every column that has ground, null where the stage has no height.</summary>
    public IReadOnlyDictionary<(int X, int Z), int>? Heights { get; init; }

    /// <summary>The ground as rectangles, for a stage with no height. Ignored where <see cref="Heights"/> is given.</summary>
    public IReadOnlyList<ColumnRect> Ground { get; init; } = [];

    /// <summary>Columns with a roof over the ground: a block over the head of someone standing there.</summary>
    public IReadOnlySet<(int X, int Z)> Covered { get; init; } = new HashSet<(int X, int Z)>();

    /// <summary>Each cell's own colour as packed RGB, drawn in place of the height tone and lit by any heights.</summary>
    public IReadOnlyDictionary<(int X, int Z), int>? Tones { get; init; }

    /// <summary>The plane the board's cells lie in; in a cut every second coordinate is a height.</summary>
    public DebugPlane Plane { get; init; } = DebugPlane.Plan;

    /// <summary>The title line drawn above the picture.</summary>
    public string Title { get; init; } = "";

    public IReadOnlyList<DebugColumns> ColumnSets => columnSets;
    public IReadOnlyList<DebugRegion> Regions => regions;
    public IReadOnlyList<DebugPath> Paths => paths;
    public IReadOnlyList<DebugMark> Marks => marks;
    public IReadOnlyList<DebugDistance> Distances => distances;
    public IReadOnlyList<DebugEdges> EdgeSets => edgeSets;

    /// <summary>Tints any set of block columns.</summary>
    public DebugBoard Columns(IEnumerable<(int X, int Z)> blocks, string label, string color, double opacity = 0.5)
    {
        columnSets.Add(new DebugColumns([.. blocks], label, color, opacity));
        return this;
    }

    /// <summary>Colours the ground of a set of columns, lit by the heights.</summary>
    public DebugBoard Painted(IEnumerable<(int X, int Z)> blocks, string label, string color)
    {
        columnSets.Add(new DebugColumns([.. blocks], label, color, 1, Ground: true));
        return this;
    }

    /// <summary>Draws a line wherever the ground crosses a multiple of <paramref name="every"/> blocks of height, on
    /// the higher side.</summary>
    public DebugBoard Contours(int every)
    {
        if (Heights is not { } heights) return this;
        int Band(int height) => (int)Math.Floor(height / (double)every);
        var lines = new List<BlockEdge>();
        foreach (var ((x, z), height) in heights)
            foreach (var (dx, dz) in Column.Steps(Neighbours.Four))
                if (heights.TryGetValue((x + dx, z + dz), out var beside) && Band(beside) < Band(height))
                    lines.Add(new BlockEdge(new Column(x, z), new Column(x + dx, z + dz)));
        return Edges(lines, $"contour, every {every} blocks up", DebugColors.Contour);
    }

    /// <summary>Tints the blocks a PGM rectangle covers.</summary>
    public DebugBoard Columns(Rectangle rectangle, string label, string color, double opacity = 0.5) =>
        Columns(RegionSpan.Cells(rectangle), label, color, opacity);

    /// <summary>Outlines a block rectangle.</summary>
    public DebugBoard Region(ColumnRect blocks, string label, string color, bool filled = true, string? kind = null)
    {
        regions.Add(new DebugRegion(blocks, label, color, filled, kind));
        return this;
    }

    /// <summary>Outlines a PGM rectangle, covering the blocks <see cref="RegionSpan.Blocks(Rectangle)"/> names.</summary>
    public DebugBoard Region(Rectangle rectangle, string label, string color, bool filled = true, string? kind = null) =>
        Region(RegionSpan.Blocks(rectangle), label, color, filled, kind);

    /// <summary>Draws block edges as lines on the boundary they cross.</summary>
    public DebugBoard Edges(IEnumerable<BlockEdge> edges, string label, string color, bool dashed = false, string tag = "")
    {
        edgeSets.Add(new DebugEdges([.. edges], label, color, dashed, tag));
        return this;
    }

    /// <summary>Draws the outline of a set of columns: every edge from a column of it to a column it does not hold,
    /// round its outside and round every hole.</summary>
    public DebugBoard Outline(Columns columns, string label, string color, bool dashed = false, string tag = "") =>
        Edges(BlockEdge.Leaving(columns, columns.Contains), label, color, dashed, tag);

    /// <summary>Draws a route through the middles of the blocks it visits.</summary>
    public DebugBoard Path(IReadOnlyList<(int X, int Z)> blocks, string label, string color,
        bool dashed = false, IReadOnlyList<bool>? roofed = null, IReadOnlyList<string>? segmentColors = null)
    {
        paths.Add(new DebugPath(blocks, label, color, dashed, roofed, segmentColors));
        return this;
    }

    public DebugBoard Mark(int x, int z, string label, string color, DebugMarkShape shape = DebugMarkShape.Dot)
    {
        marks.Add(new DebugMark(x, z, label, color, shape));
        return this;
    }

    /// <summary>A legend entry for something drawn without a label of its own, such as the colours a route's
    /// segments take.</summary>
    public DebugBoard Key(string color, string text)
    {
        keys.Add((color, text));
        return this;
    }

    public IReadOnlyList<(string Color, string Text)> Keys => keys;

    /// <summary>An arrow between two blocks labelled with a text the caller measured, such as a walk distance.</summary>
    public DebugBoard Distance((int X, int Z) from, (int X, int Z) to, string label, string color = DebugColors.Measure)
    {
        distances.Add(new DebugDistance(from, to, label, color));
        return this;
    }

    /// <summary>The straight distance between two blocks' middles, in blocks, as a label.</summary>
    public DebugBoard Straight((int X, int Z) from, (int X, int Z) to, string color = DebugColors.Measure)
    {
        var length = new Column(from.X, from.Z).DistanceTo(new Column(to.X, to.Z));
        return Distance(from, to, $"{length.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} blocks", color);
    }

    /// <summary>The clear blocks between two rectangles, drawn between the nearest pair of their blocks: the
    /// number of empty blocks a player crosses along x, along z, or both for a diagonal gap. Adjacent or
    /// overlapping rectangles draw nothing.</summary>
    public DebugBoard Gap(ColumnRect first, ColumnRect second, string color = DebugColors.Measure)
    {
        var clearX = Math.Max(Math.Max(first.MinX - second.MaxX, second.MinX - first.MaxX), 0);
        var clearZ = Math.Max(Math.Max(first.MinZ - second.MaxZ, second.MinZ - first.MaxZ), 0);
        if (clearX == 0 && clearZ == 0) return this;

        (int X, int Z) Nearest(ColumnRect source, ColumnRect target) => (
            Math.Clamp(target.Centre.X, source.MinX, source.LastX),
            Math.Clamp(target.Centre.Z, source.MinZ, source.LastZ));

        // The arrow runs over the clear blocks: from the first of them to the last.
        var start = Nearest(first, second);
        var end = Nearest(second, first);
        if (clearX > 0)
        {
            var firstIsWest = first.MaxX <= second.MinX;
            start.X = firstIsWest ? first.MaxX : first.MinX - 1;
            end.X = firstIsWest ? second.MinX - 1 : second.MaxX;
        }
        if (clearZ > 0)
        {
            var firstIsNorth = first.MaxZ <= second.MinZ;
            start.Z = firstIsNorth ? first.MaxZ : first.MinZ - 1;
            end.Z = firstIsNorth ? second.MinZ - 1 : second.MaxZ;
        }

        var label = clearX > 0 && clearZ > 0 ? $"{clearX} × {clearZ} blocks" : $"{Math.Max(clearX, clearZ)} blocks";
        return Distance(start, end, label, color);
    }

    /// <summary>The same board with every second coordinate negated, so a cut draws with its heights rising up the page.</summary>
    internal DebugBoard Upright()
    {
        static (int X, int Z) Flip((int X, int Z) cell) => (cell.X, -cell.Z);
        static ColumnRect FlipRect(ColumnRect rect) => new(rect.MinX, 1 - rect.MaxZ, rect.MaxX, 1 - rect.MinZ);
        static Column FlipColumn(Column column) => new(column.X, -column.Z);

        var upright = new DebugBoard
        {
            Heights = Heights?.ToDictionary(entry => Flip(entry.Key), entry => entry.Value),
            Tones = Tones?.ToDictionary(entry => Flip(entry.Key), entry => entry.Value),
            Ground = [.. Ground.Select(FlipRect)],
            Covered = Covered.Select(Flip).ToHashSet(),
            Title = Title,
            Plane = Plane,
        };
        upright.keys.AddRange(keys);
        upright.columnSets.AddRange(columnSets.Select(set => set with { Blocks = [.. set.Blocks.Select(Flip)] }));
        upright.regions.AddRange(regions.Select(region => region with { Blocks = FlipRect(region.Blocks) }));
        upright.paths.AddRange(paths.Select(path => path with { Blocks = [.. path.Blocks.Select(Flip)] }));
        upright.marks.AddRange(marks.Select(mark => mark with { Z = -mark.Z }));
        upright.distances.AddRange(distances.Select(distance => distance with { From = Flip(distance.From), To = Flip(distance.To) }));
        upright.edgeSets.AddRange(edgeSets.Select(set => set with
        {
            Edges = [.. set.Edges.Select(edge => new BlockEdge(FlipColumn(edge.Inside), FlipColumn(edge.Outside)))],
        }));
        return upright;
    }
}

/// <summary>The overlay colours the debug picture uses, one per kind of thing, so a goal is the same colour in
/// every picture a reader meets. None is a block colour.</summary>
public static class DebugColors
{
    public const string Monument = "#f2c200";
    public const string Wool = "#e0409a";
    public const string Spawn = "#2fa84f";
    public const string BuildZone = "#1e88e5";
    public const string Room = "#8e44ad";
    public const string Piece = "#e53935";
    public const string Attack = "#e53935";
    public const string Defence = "#1e5bd8";
    public const string Measure = "#111111";
    public const string Contour = "#4a3424";
}
