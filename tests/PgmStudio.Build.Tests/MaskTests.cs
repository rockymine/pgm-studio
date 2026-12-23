using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>What each mask holds on.</summary>
public sealed class MaskTests
{
    private static MaskPosition At(int top = 20, int depth = 0, int? slope = 0, int below = Blocks.Grass, int data = 0) =>
        new((3, 4), (3, 4), top, depth, slope, There: (Blocks.Stone, 0), Below: (below, data));

    [Test]
    public async Task A_span_leaves_its_lower_degree_out_and_takes_both_heights()
    {
        var slope = new SlopeMask(10, 30);
        await Assert.That(new[] { 10, 11, 30, 31 }.Select(degrees => slope.Holds(At(slope: degrees))))
            .IsEquivalentTo([false, true, true, false]);
        var height = new HeightMask(15, 25);
        await Assert.That(new[] { 14, 15, 25, 26 }.Select(top => height.Holds(At(top)))).IsEquivalentTo([false, true, true, false]);
    }

    [Test]
    public async Task A_slope_nobody_read_never_passes_a_slope_mask()
    {
        await Assert.That(new SlopeMask(UpTo: 90).Holds(At(slope: null))).IsFalse();
        await Assert.That(new SlopeMask().Holds(At(slope: null))).IsTrue();
    }

    [Test]
    public async Task A_depth_takes_that_many_courses_from_the_top()
    {
        var depth = new DepthMask(2);
        await Assert.That(new[] { 0, 1, 2 }.Select(under => depth.Holds(At(depth: under)))).IsEquivalentTo([true, true, false]);
    }

    [Test]
    public async Task A_block_mask_reads_the_block_it_is_told_to_and_its_data_where_stated()
    {
        await Assert.That(new BlockMask([(Blocks.Stone, 0)]).Holds(At())).IsTrue();
        await Assert.That(new BlockMask([(Blocks.Stone, 0)], Below: true).Holds(At())).IsFalse();
        await Assert.That(new BlockMask([(Blocks.Dirt, 2)], Below: true).Holds(At(below: Blocks.Dirt, data: 1))).IsFalse();
        await Assert.That(new BlockMask([(Blocks.Dirt, null)], Below: true).Holds(At(below: Blocks.Dirt, data: 1))).IsTrue();
    }

    [Test]
    public async Task A_draw_passes_its_share_of_the_columns()
    {
        var cells = Enumerable.Range(0, 100).SelectMany(x => Enumerable.Range(0, 100).Select(z => (x, z))).ToList();
        int Passing(Mask mask) => cells.Count(cell => mask.Holds(new MaskPosition(cell, cell, 20)));

        await Assert.That(Passing(new DrawMask(0.3, 5))).IsBetween(2700, 3300);
        await Assert.That(Passing(new DrawMask(0, 5))).IsEqualTo(0);
        await Assert.That(Passing(new PatchMask(0, 9, 5))).IsEqualTo(0);
    }

    [Test]
    public async Task A_block_mask_that_says_not_passes_every_other_block()
    {
        await Assert.That(new BlockMask([(Blocks.Stone, null)], Not: true).Holds(At())).IsFalse();
        await Assert.That(new BlockMask([(Blocks.Sand, null)], Not: true).Holds(At())).IsTrue();
    }

    [Test]
    public async Task Lone_draws_never_lie_side_by_side_off_the_mirror_line_and_repeat_in_the_image()
    {
        var fold = new Fold(FoldMode.MirrorX);
        var around = new MaskSurroundings(new VoxelWorld(), new WorldProvenance(), fold.Canonical);
        var lone = new LoneDrawMask(0.5, 9);
        var cells = Enumerable.Range(-20, 40).SelectMany(x => Enumerable.Range(0, 40).Select(z => new Column(x, z))).ToList();
        var passing = cells.Where(cell => lone.Holds(new MaskPosition(cell, fold.Canonical(cell.X, cell.Z), 20, Around: around))).ToHashSet();

        await Assert.That(passing.Count).IsGreaterThan(100);
        await Assert.That(passing.Where(cell => cell.X is not (-1 or 0)).SelectMany(cell => cell.Beside()).Any(passing.Contains)).IsFalse();
        await Assert.That(passing.All(cell => passing.Contains(fold.ImageCell(cell.X, cell.Z, 1)))).IsTrue();
    }

    [Test]
    public async Task Open_sides_hold_beside_air_and_plants_and_not_beside_a_solid_block()
    {
        var world = new VoxelWorld();
        var at = new MaskPosition((3, 4), (3, 4), 20, Around: new MaskSurroundings(world, new WorldProvenance(), (x, z) => (x, z)));
        var open = new OpenSidesMask(BlockTag.Growing);
        world.SetBlock(4, 20, 4, Blocks.TallGrass, 1);
        world.SetBlock(2, 21, 4, Blocks.Stone, 0);

        await Assert.That(open.Holds(at)).IsTrue();
        await Assert.That(open.Holds(at.At(21))).IsFalse();
    }

    [Test]
    public async Task An_owner_mask_asks_who_laid_the_block_and_null_stands_for_nobody()
    {
        var record = new WorldProvenance();
        record.Lay(3, 4, 0, 19, new PieceId(PieceKinds.Shape, "hill", 0));
        var over = new MaskPosition((3, 4), (3, 4), 19, Around: new MaskSurroundings(new VoxelWorld(), record, (x, z) => (x, z))).At(20);

        await Assert.That(new OwnerMask([PieceKinds.Shape], Below: true).Holds(over)).IsTrue();
        await Assert.That(new OwnerMask([PieceKinds.House, null], Below: true).Holds(over)).IsFalse();
        await Assert.That(new OwnerMask([null]).Holds(over)).IsTrue();
        await Assert.That(new OwnerMask([null]).Holds(over.At(19))).IsFalse();
    }
}
