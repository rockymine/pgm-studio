using PgmStudio.Build.Masks;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Paint;

/// <summary>One block a theme lays in a column.</summary>
/// <param name="Y">Its course.</param>
/// <param name="Id">Its block id.</param>
/// <param name="Data">Its block data.</param>
/// <param name="Rule">The id of the rule that lays it.</param>
public readonly record struct ThemedBlock(int Y, int Id, int Data, string Rule);

/// <summary>Lays themes on columns, each block by the last rule that holds there.</summary>
/// <param name="around">What the masks look at.</param>
/// <param name="ground">What a height stack measures from, or null for world Y.</param>
/// <param name="teamAt">The team colour of a cell, or -1; null for none anywhere.</param>
public sealed class ThemeColumns(MaskSurroundings around, SmoothedGround? ground = null, Func<int, int, int>? teamAt = null)
{
    private const string BedrockCourse = "bedrock";

    private readonly Dictionary<ThemePaint, IReadOnlyList<ReadRule>> read = new(ReferenceEqualityComparer.Instance);

    private sealed record ReadRule(PaintRule Rule, IReadOnlyList<Mask> Masks, bool OnTop);

    /// <summary>The blocks of a column, top course first, over whatever stands there.</summary>
    /// <param name="cell">The column.</param>
    /// <param name="decided">What paints it.</param>
    public IEnumerable<ThemedBlock> Of(Column cell, ColumnDecision decided)
    {
        var (column, top) = (decided.Column, decided.Column.SurfaceTop - 1);
        var floor = Floor(column);
        var laying = new ReadRule?[Math.Max(0, top - floor + 1)];
        for (var course = 0; course < laying.Length; course++) laying[course] = At(cell, decided, floor + course);
        var under = top;
        while (under > floor && laying[under - floor] is null or { OnTop: true }) under--;
        for (var y = top; y >= floor;)
        {
            var (rule, low) = (laying[y - floor], y);
            while (low > floor && ReferenceEquals(laying[low - 1 - floor], rule)) low--;
            if (rule is not null)
            {
                var material = y == top && decided.Top is { } taken ? taken : rule.Rule.Material!;
                for (var course = y; course >= low; course--)
                {
                    var (id, data) = material.Resolve(Context(cell, decided, rule, course, (rule.OnTop ? top : under) - course, course - low));
                    yield return new ThemedBlock(course, id, data, rule.Rule.Id);
                }
            }
            y = low - 1;
        }
        if (column.Base == 0) yield return new ThemedBlock(0, Blocks.Bedrock, 0, BedrockCourse);
    }

    /// <summary>What decided the top course of a column, or null where no rule lays an open one.</summary>
    /// <param name="cell">The column.</param>
    /// <param name="decided">What paints it.</param>
    public SurfaceChoice? Choice(Column cell, ColumnDecision decided)
    {
        var top = decided.Column.SurfaceTop - 1;
        if (decided.Column.Covered || top < Floor(decided.Column) || At(cell, decided, top) is not { } rule) return null;
        return new SurfaceChoice(rule.Rule.Id, Materials.Decided(rule.Rule.Material!, Context(cell, decided, rule, top, 0, 0)));
    }

    private static int Floor(ColumnProfile column) => Math.Max(1, column.Base);

    private ReadRule? At(Column cell, ColumnDecision decided, int y)
    {
        var rules = Read(decided.Paint.Theme);
        var position = new MaskPosition(cell, decided.Sample, decided.Column.SurfaceTop - 1, Slope: decided.Column.Slope, Around: around).At(y);
        for (var index = rules.Count - 1; index >= 0; index--)
            if (!(rules[index].OnTop && decided.Column.Covered) && !(decided.Column.Base > 0 && rules[index].Rule.Id == BedrockCourse) && Mask.AllHold(rules[index].Masks, in position)) return rules[index];
        return null;
    }

    private IReadOnlyList<ReadRule> Read(ThemePaint theme) => read.TryGetValue(theme, out var known) ? known
        : read[theme] = [.. theme.Rules.Select(rule => new ReadRule(rule, [.. rule.Masks.Select(mask => mask.Read(around))], rule.Masks.Any(mask => mask is DepthMask)))];

    private BucketContext Context(Column cell, ColumnDecision decided, ReadRule rule, int y, int depth, int height) =>
        new(cell.X, y, cell.Z, rule.OnTop ? TerrainBucket.Surface : TerrainBucket.Fill, depth, teamAt?.Invoke(cell.X, cell.Z) ?? -1, decided.Column.PerimeterArc, height,
            decided.Column.PerimeterTurn, decided.Column.PerimeterRun, decided.Column.Inset, decided.Column.Slope)
        { Sample = decided.Sample, Ground = ground, Turn = decided.Turn };
}
