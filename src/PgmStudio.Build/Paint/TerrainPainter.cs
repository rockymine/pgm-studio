using PgmStudio.Build.Masks;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;
using PgmStudio.Vocabulary;
namespace PgmStudio.Build.Paint;

/// <summary>What paints one cell: its theme, the image it lies on and the theme's name.</summary>
/// <param name="Theme">What paints the column.</param>
/// <param name="Image">The image whose piece paints it, 0 for the drawn one.</param>
/// <param name="Name">The theme's name in the build record.</param>
/// <param name="Over">What the painted shape stands on, or null for a whole column.</param>
public readonly record struct CellPaint(ThemePaint Theme, int Image = 0, string Name = PieceDefaults.Theme, StoodOn? Over = null);

/// <summary>What paints one column.</summary>
/// <param name="Column">The column's facts.</param>
/// <param name="Sample">The column whose noise it shares.</param>
/// <param name="Paint">What paints its cell.</param>
/// <param name="Top">The material a dropped patch takes, or null.</param>
/// <param name="Turn">The turn of the piece that paints it.</param>
public readonly record struct ColumnDecision(ColumnProfile Column, Column Sample, CellPaint Paint, TerrainMaterial? Top, Turn Turn = Turn.None);

/// <summary>Paints the bare stone of the ground with the themes of a map, stamps left as they stand.</summary>
public static class TerrainPainter
{
    /// <summary>Paints the whole footprint with one theme.</summary>
    public static void Paint(VoxelWorld world, WorldProvenance record, IReadOnlyDictionary<Column, int> surfaceTop, ThemePaint theme,
        Func<int, int, int>? teamDamageAt = null, Func<int, int, Column>? sampleOf = null)
        => Paint(world, record, surfaceTop, (_, _) => new CellPaint(theme), teamDamageAt, sampleOf);

    /// <summary>Paint each layer against its own surface and theme, lowest layer first and pieces' layers ahead of the ground's.</summary>
    public static void Paint(VoxelWorld world, WorldProvenance record,
        IReadOnlyDictionary<string, IReadOnlyDictionary<Column, int>> surfaceByLayer,
        Func<string, int, int, CellPaint> paintAt, Func<string, int, int, int>? teamDamageAt = null,
        Func<int, int, Column>? sampleOf = null,
        IReadOnlyDictionary<string, IReadOnlyDictionary<Column, int>>? floorByLayer = null,
        IReadOnlySet<string>? pieceLayers = null, IReadOnlyList<GroundMove>? moves = null, IReadOnlyList<Frame>? images = null,
        IReadOnlyList<DrawnShape>? shapes = null)
    {
        foreach (var (layer, tops) in surfaceByLayer
                     .OrderBy(entry => pieceLayers?.Contains(entry.Key) == true ? 0 : 1)
                     .ThenBy(entry => Lowest(entry.Value)))
            Paint(world, record, tops, (x, z) => paintAt(layer, x, z),
                  teamDamageAt is null ? null : (x, z) => teamDamageAt(layer, x, z), sampleOf,
                  floorByLayer?.GetValueOrDefault(layer), moves, images, shapes);
    }

    private static int Lowest(IReadOnlyDictionary<Column, int> tops) =>
        tops.Count == 0 ? int.MinValue : tops.Values.Min();

    /// <summary>Paint every stone block of a layer, one step a theme and image.</summary>
    /// <param name="world">The world painted.</param>
    /// <param name="record">The log each step is appended to.</param>
    /// <param name="surfaceTop">The first air course over each column.</param>
    /// <param name="paintAt">What paints each cell.</param>
    /// <param name="teamDamageAt">The team colour of each cell, or -1.</param>
    /// <param name="sampleOf">The column each column shares its noise with.</param>
    /// <param name="floorAt">The lowest course of each column, 0 where null.</param>
    /// <param name="moves">What made the ground, in order.</param>
    /// <param name="images">The frame of each image.</param>
    /// <param name="shapes">Every shape the ground was drawn with.</param>
    public static void Paint(VoxelWorld world, WorldProvenance record, IReadOnlyDictionary<Column, int> surfaceTop,
        Func<int, int, CellPaint> paintAt, Func<int, int, int>? teamDamageAt = null,
        Func<int, int, Column>? sampleOf = null,
        IReadOnlyDictionary<Column, int>? floorAt = null, IReadOnlyList<GroundMove>? moves = null, IReadOnlyList<Frame>? images = null,
        IReadOnlyList<DrawnShape>? shapes = null)
    {
        var team = teamDamageAt ?? ((_, _) => -1);
        var profile = new TerrainProfile(world, surfaceTop, floorAt, sampleOf: sampleOf);
        var painted = new OrderedDictionary<PieceId, OrderedDictionary<string, List<LaidBlock>>>();
        var themes = new ThemeColumns(new MaskSurroundings(world, sampleOf ?? ((x, z) => (x, z)), Record: record), profile.Ground, team, images,
            shapes is null ? null : new ShapeCounts(record, shapes, images ?? [default], sampleOf ?? ((x, z) => (x, z))));
        var own = new OwnCourses(world, moves ?? [], surfaceTop, paintAt, images);
        foreach (var (cell, whole) in Decide(profile, paintAt, themes, sampleOf, images))
        foreach (var (decided, from) in own.Split(cell, whole, themes))
        {
            var piece = new PieceId(PieceKinds.Paint, decided.Paint.Name, decided.Paint.Image);
            if (!painted.TryGetValue(piece, out var parts)) painted[piece] = parts = [];
            foreach (var (y, id, data, rule) in themes.Of(cell, decided))
            {
                if (y < from) continue;
                var top = decided.Column.SurfaceTop - 1;
                if (!OnBareStone.Holds(new MaskPosition(cell, decided.Sample, top, top - y, decided.Column.Slope,
                        There: BlockRead.Of(world, cell.X, y, cell.Z).Block))) continue;
                if (!parts.TryGetValue(rule, out var blocks)) parts[rule] = blocks = [];
                blocks.Add(new LaidBlock(cell.X, y, cell.Z, id, data));
            }
        }
        foreach (var (piece, parts) in painted)
            Commit.Write(world, record, BuildOperations.Paint, piece, [],
                [.. parts.Select(part => ((string?)part.Key, (IReadOnlyList<LaidBlock>)part.Value))]);
    }

    /// <summary>The turn of the piece that lays <paramref name="paint"/>, none where no images are given.</summary>
    internal static Turn TurnOf(IReadOnlyList<Frame>? images, in CellPaint paint) => images?[paint.Image].Turn ?? Turn.None;

    /// <summary>What paints each column of <paramref name="profile"/>, dropped patches settled (<see cref="SurfacePatches"/>).</summary>
    public static IEnumerable<KeyValuePair<Column, ColumnDecision>> Decide(
        TerrainProfile profile, Func<int, int, CellPaint> paintAt, ThemeColumns themes,
        Func<int, int, Column>? sampleOf = null, IReadOnlyList<Frame>? images = null)
    {
        var decided = new List<KeyValuePair<Column, ColumnDecision>>();
        var patchColumns = new Dictionary<Column, PatchColumn>();
        foreach (var (cell, column) in profile.Columns())
        {
            var sample = sampleOf?.Invoke(cell.X, cell.Z) ?? cell;
            var paint = paintAt(cell.X, cell.Z);
            var turn = TurnOf(images, paint);
            var decision = new ColumnDecision(column, sample, paint, null, turn);
            decided.Add(new(cell, decision));
            if (!column.Structure && themes.Choice(cell, decision) is { } choice)
                patchColumns[cell] = new PatchColumn(choice, paint.Theme, sample);
        }
        var settled = SurfacePatches.Settle(patchColumns);
        if (settled.Count == 0) return decided;
        return decided.Select(entry => settled.TryGetValue(entry.Key, out var taken)
            ? new KeyValuePair<Column, ColumnDecision>(entry.Key,
                entry.Value with { Top = taken.Material })
            : entry);
    }

    private static readonly BlockMask OnBareStone = new([(Blocks.Stone, 0)]);
}
