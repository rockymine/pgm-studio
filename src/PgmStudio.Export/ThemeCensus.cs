using PgmStudio.Geom;
using System.Text;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Scan;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export;

/// <summary>Counts a built board's ground cells by the theme of the paint step that set their ground (<c>GET /map/{slug}/themes/census</c>).</summary>
public static class ThemeCensus
{
    /// <summary>One theme's share of the board — a registered theme id, the map default where no shape claims a
    /// cell, <c>material:</c> and a shape's id where the shape states what it is made of, or <c>unpainted</c>
    /// where the paint stage decided nothing. <see cref="Materials"/> is the distinct surface blocks its cells
    /// carry, as <c>id:data name</c>, most frequent first and cut at twelve; <see cref="MaterialCount"/> is the true
    /// count whether or not the list was cut.</summary>
    public sealed record Row(string Id, int Cells, double Share, IReadOnlyList<string> Materials, int MaterialCount);

    /// <summary>Two themes that share a border, <see cref="A"/> ordered before <see cref="B"/> so a pair is
    /// named once, and how many 4-neighbour cell pairs cross from one to the other.</summary>
    public sealed record Border(string A, string B, int Cells);

    /// <summary>The census: how many themes the ground carries, how many distinct <c>id:data</c> surface blocks
    /// the whole board spends, one row per theme largest first, and every bordering pair largest first.</summary>
    public sealed record Result(int Themes, int Palette, IReadOnlyList<Row> ByTheme, IReadOnlyList<Border> Adjacency);

    // The two neighbours that, taken over every cell, enumerate every 4-neighbour pair once: a cell's own
    // right and down neighbour cover every horizontal and vertical adjacency on the board exactly once.
    private static readonly (int Dx, int Dz)[] HalfNeighbours = [(1, 0), (0, 1)];

    /// <summary>What the census calls a cell the paint set no block of.</summary>
    public const string Unpainted = "unpainted";

    /// <summary>The census over every cell of <paramref name="built"/>'s surface.</summary>
    public static Result Compute(BuiltWorld built)
    {
        var paints = built.Provenance.Steps.Where(step => step.Kind == BuildStepKinds.Paint).ToList();
        var themeAt = new Dictionary<(int X, int Z), string>();
        foreach (var (cell, top) in built.Surface)
            themeAt[cell] = ThemeOf(paints, cell, top) ?? Unpainted;

        var cellsOf = new Dictionary<string, List<(int X, int Z)>>();
        foreach (var (cell, themeId) in themeAt)
        {
            if (!cellsOf.TryGetValue(themeId, out var cells)) cellsOf[themeId] = cells = [];
            cells.Add(cell);
        }

        var total = built.Surface.Count;
        var palette = new HashSet<(int Id, int Data)>();
        var byTheme = cellsOf
            .Select(entry => RowOf(built, entry.Key, entry.Value, total, palette))
            .OrderByDescending(row => row.Cells)
            .ToList();

        var borders = new Dictionary<(string A, string B), int>();
        foreach (var (cell, here) in themeAt)
            foreach (var (dx, dz) in HalfNeighbours)
            {
                var side = (cell.X + dx, cell.Z + dz);
                if (!themeAt.TryGetValue(side, out var there) || there == here) continue;
                var pair = string.CompareOrdinal(here, there) <= 0 ? (here, there) : (there, here);
                borders[pair] = borders.GetValueOrDefault(pair) + 1;
            }
        var adjacency = borders
            .OrderByDescending(entry => entry.Value)
            .Select(entry => new Border(entry.Key.A, entry.Key.B, entry.Value))
            .ToList();

        return new Result(byTheme.Count, palette.Count, byTheme, adjacency);
    }

    private static Row RowOf(BuiltWorld built, string themeId, List<(int X, int Z)> cells,
        int total, HashSet<(int Id, int Data)> palette)
    {
        var materials = new Dictionary<(int Id, int Data), int>();
        foreach (var cell in cells)
        {
            var block = SurfaceBlock(built, cell);
            palette.Add(block);
            materials[block] = materials.GetValueOrDefault(block) + 1;
        }
        var named = materials
            .OrderByDescending(entry => entry.Value)
            .Take(12)
            .Select(entry => $"{entry.Key.Id}:{entry.Key.Data} {BlockPalette.Name(entry.Key.Id, entry.Key.Data)}")
            .ToList();
        return new Row(themeId, cells.Count, total == 0 ? 0 : (double)cells.Count / total,
            named, materials.Count);
    }

    /// <summary>The census as characters: one line per theme with its share and its materials, then every
    /// border between two themes and how many cells cross it.</summary>
    public static string Render(Result census)
    {
        var cells = census.ByTheme.Sum(row => row.Cells);
        var text = new StringBuilder();
        text.Append($"THEMES  {census.Themes} themes over {cells} ground cells, {census.Palette} distinct "
            + "surface blocks\n");
        foreach (var row in census.ByTheme)
            text.Append($"  {row.Id}  {row.Cells} cells ({row.Share * 100:F1}%)  "
                + $"{string.Join(", ", row.Materials)}\n");
        text.Append("borders:\n");
        foreach (var border in census.Adjacency)
            text.Append($"  {border.A} | {border.B}  {border.Cells} cells\n");
        return text.ToString();
    }

    /// <summary>The block a cell's surface reads as in the finished world — the first block found scanning
    /// down from the course under <see cref="BuiltWorld.Surface"/>, since a cut or a levelling leaves the
    /// recorded surface over air, and air is not a material a theme spends. Air where the column is empty.</summary>
    private static (int Id, int Data) SurfaceBlock(BuiltWorld built, (int X, int Z) cell)
    {
        for (var y = built.Surface[cell] - 1; y >= 0; y--)
        {
            var block = built.World.GetBlock(cell.X, y, cell.Z);
            if (block.Id != 0) return block;
        }
        return (0, 0);
    }

    private static string? ThemeOf(IReadOnlyList<BuildStep> paints, (int X, int Z) cell, int top)
    {
        var (theme, highest) = ((string?)null, -1);
        foreach (var step in paints)
            if (step.Courses.TryGetValue(cell, out var set) && set.Intersect(CourseSet.Span(0, top - 1)) is { IsEmpty: false } under
                && under.Highest >= highest)
                (theme, highest) = (step.Thing, under.Highest);
        return theme;
    }
}
