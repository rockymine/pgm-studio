using PgmStudio.Build.Dressing;
using PgmStudio.Build.Overlay;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Tests;

/// <summary>What each mask holds on, and that the plants of a cover grow only where theirs do.</summary>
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
    public async Task Ferns_and_grass_grow_on_grass_and_dirt_and_never_on_sand_or_stone()
    {
        var growths = PlantGrowth.Of(new FloraSpec(FernShare: 1, FlowerShare: 0), 7);
        await Assert.That(PlantGrowth.At(growths, At(below: Blocks.Grass))).IsEqualTo(DressingPalette.Fern);
        await Assert.That(PlantGrowth.At(growths, At(below: Blocks.Dirt))).IsEqualTo(DressingPalette.Fern);
        foreach (var bare in new[] { Blocks.Sand, Blocks.Stone, Blocks.Mycelium })
            await Assert.That(PlantGrowth.At(growths, At(below: bare))).IsNull();
    }
}
