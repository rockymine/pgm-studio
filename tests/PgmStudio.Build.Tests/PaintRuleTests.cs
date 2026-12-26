using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Paint;

namespace PgmStudio.Build.Tests;

/// <summary>
/// What a board's paint rules guarantee: the first rule a column meets lays its material over that many top
/// courses, every mask of a rule must hold, a column no rule meets keeps its theme, and a covered column
/// or bedrock is never laid on.
/// </summary>
public sealed class PaintRuleTests
{
    private const int Rock = 4, Sand = 12, Gravel = 13;

    private static ColumnProfile Column(int top, int slope, bool covered = false) =>
        new(top, VoidEdge: false, OpenEdge: false, ClosedEdge: false, VoidDrop: -1, TerrainDrop: -1, Slope: slope,
            Covered: covered);

    private static readonly TerrainTheme Theme = TerrainTheme.Default with
    {
        Surface = new BucketSetting(new SolidMaterial(Blocks.Grass), Depth: 1),
        Fill = new SolidMaterial(Blocks.Dirt),
    };

    private static int[] Laid(ColumnProfile column, PaintRule? rule) =>
        [.. TerrainPainter.ColumnBlocks(0, 0, column, Theme, rule: rule).Select(block => block.Id)];

    private static PaintRule? First(ColumnProfile column, params PaintRule[] rules) =>
        PaintRule.First(rules, (0, 0), column, (0, 0));

    [Test]
    public async Task The_first_rule_a_column_meets_lays_and_a_later_one_never_does()
    {
        PaintRule[] rules = [new(new SolidMaterial(Rock), [new SlopeMask(Above: 40)]), new(new SolidMaterial(Sand), [])];

        await Assert.That(First(Column(20, 50), rules)!.Material).IsEqualTo(new SolidMaterial(Rock));
        await Assert.That(First(Column(20, 10), rules)!.Material).IsEqualTo(new SolidMaterial(Sand));
        await Assert.That(First(Column(20, 40), rules[0])).IsNull().Because("steeper than 40, not 40 itself");
    }

    [Test]
    public async Task A_rule_lays_its_depth_of_top_courses_and_the_theme_paints_under_it()
    {
        var blocks = Laid(Column(20, 0), new PaintRule(new SolidMaterial(Sand), [new DepthMask(2)]));

        await Assert.That(blocks[0]).IsEqualTo(Sand);
        await Assert.That(blocks[1]).IsEqualTo(Sand);
        await Assert.That(blocks[2]).IsEqualTo(Blocks.Dirt);
        await Assert.That(Laid(Column(20, 0), null)[0]).IsEqualTo(Blocks.Grass).Because("no rule keeps the theme");
    }

    [Test]
    public async Task Every_condition_a_rule_states_must_hold()
    {
        var banded = new PaintRule(new SolidMaterial(Gravel), [new HeightMask(15, 25), new SlopeMask(UpTo: 30),
                                   new CellsMask(new HashSet<Column> { (0, 0) })]);

        await Assert.That(First(Column(20, 10), banded)).IsNotNull();
        await Assert.That(First(Column(30, 10), banded)).IsNull().Because("its top course stands above 25");
        await Assert.That(First(Column(12, 10), banded)).IsNull().Because("its top course stands under 15");
        await Assert.That(First(Column(20, 45), banded)).IsNull().Because("it is steeper than 30");
        await Assert.That(PaintRule.First([banded], (1, 0), Column(20, 10), (1, 0))).IsNull()
            .Because("the cell is not among the ones the rule may lay on");
    }

    [Test]
    public async Task A_covered_column_takes_no_rule_and_bedrock_is_never_laid_on()
    {
        PaintRule[] everywhere = [new(new SolidMaterial(Sand), [])];

        await Assert.That(First(Column(20, 0, covered: true), everywhere)).IsNull();
        var blocks = Laid(Column(20, 0), everywhere[0]);
        await Assert.That(blocks[^1]).IsEqualTo(Blocks.Bedrock);
    }

    [Test]
    public async Task Noise_lays_patches_and_reads_the_same_at_the_same_sample()
    {
        var patchy = new PaintRule(new SolidMaterial(Sand), [new NoiseMask(6, 0.5, 3)]);
        var laid = 0;
        for (var x = 0; x < 40; x++)
            for (var z = 0; z < 40; z++)
                if (PaintRule.First([patchy], (x, z), Column(20, 0), (x, z)) is not null) laid++;

        await Assert.That(laid).IsGreaterThan(200).And.IsLessThan(1400).Because("about half the ground, in patches");
        await Assert.That(PaintRule.First([patchy], (5, 5), Column(20, 0), (30, 30)) is null)
            .IsEqualTo(PaintRule.First([patchy], (30, 30), Column(20, 0), (30, 30)) is null)
            .Because("the noise is read at the sample, so a mirrored cell meets the rule its image does");
    }

    [Test]
    [Arguments(new[] { Blocks.Grass }, 1)]
    [Arguments(new[] { Blocks.Grass, Blocks.Dirt }, 4)]
    [Arguments(new[] { Blocks.Dirt }, 0)]
    public async Task A_rule_lays_from_the_top_down_to_the_first_block_it_may_not_replace(int[] replaces, int laid)
    {
        var rule = new PaintRule(new SolidMaterial(Sand), [new DepthMask(4), new BlockMask([.. replaces.Select(id => (id, (int?)null))])]);
        var tops = Enumerable.Range(0, 5).SelectMany(x => Enumerable.Range(0, 5).Select(z => (Cell: new Column(x, z), Top: 20))).ToDictionary(at => at.Cell, at => at.Top);
        var world = new VoxelWorld();
        foreach (var (cell, top) in tops)
            for (var y = 0; y < top; y++) world.SetBlock(cell.X, y, cell.Z, Blocks.Stone, 0);

        TerrainPainter.Paint(world, new WorldProvenance(), tops, (_, _) => new CellPaint(Theme with { WallEnabled = false }, Rules: [rule]));

        var courses = Enumerable.Range(1, 19).Reverse().Select(y => world.GetBlock(2, y, 2).Id).ToList();
        await Assert.That(courses.TakeWhile(id => id == Sand).Count()).IsEqualTo(laid);
        await Assert.That(courses.Count(id => id == Sand)).IsEqualTo(laid);
        await Assert.That(courses[0]).IsEqualTo(laid == 0 ? Blocks.Grass : Sand);
    }

    [Test]
    public async Task A_column_whose_top_a_rule_may_not_replace_takes_the_next_rule()
    {
        PaintRule[] rules = [new(new SolidMaterial(Rock), [new BlockMask([(Blocks.Dirt, null)])]), new(new SolidMaterial(Sand), [new BlockMask([(Blocks.Grass, 0)])])];

        await Assert.That(PaintRule.First(rules, (0, 0), Column(20, 0), (0, 0), (Blocks.Grass, 0))!.Material).IsEqualTo(new SolidMaterial(Sand));
        await Assert.That(PaintRule.First(rules, (0, 0), Column(20, 0), (0, 0), (Blocks.Grass, 1))).IsNull().Because("only the stated variant is replaced");
    }

    [Test]
    public async Task A_small_patch_keeps_its_own_rule_where_the_rule_around_it_may_not_replace_its_block()
    {
        PaintRule[] rules = [new(new SolidMaterial(Rock), [new BlockMask([(Blocks.Grass, null)])]), new(new SolidMaterial(Sand), [])];
        var tops = Enumerable.Range(0, 12).SelectMany(x => Enumerable.Range(0, 12).Select(z => new Column(x, z))).ToDictionary(cell => cell, _ => 20);
        var world = new VoxelWorld();
        foreach (var (cell, top) in tops)
            for (var y = 0; y < top; y++) world.SetBlock(cell.X, y, cell.Z, Blocks.Stone, 0);
        var spotted = Theme with { Surface = new BucketSetting(new SpotMaterial(), Depth: 1), WallEnabled = false, PatchFloor = 16 };

        TerrainPainter.Paint(world, new WorldProvenance(), tops, (_, _) => new CellPaint(spotted, Rules: rules));

        foreach (var cell in tops.Keys.Where(cell => cell is { X: > 0 and < 11, Z: > 0 and < 11 }))
            await Assert.That(world.GetBlock(cell.X, 19, cell.Z).Id).IsEqualTo(SpotMaterial.Dirty(cell) ? Sand : Rock);
    }

    private sealed record SpotMaterial : TerrainMaterial
    {
        public static bool Dirty(Column cell) => cell is { X: 5 or 6, Z: 5 or 6 };

        public override TerrainMaterial? Pick(in BucketContext ctx) =>
            new SolidMaterial(Dirty(ctx.Sample) ? Blocks.Dirt : Blocks.Grass);
    }
}
