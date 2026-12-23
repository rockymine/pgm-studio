using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Painting;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>The patch floor: a connected patch of one surface smaller than its theme's floor takes the
/// surface of the ground round it, a patch at the floor or over it keeps its own, a held rule's columns are never
/// settled, and a mirrored board settles alike on both halves.</summary>
public sealed class SurfacePatchesTests
{
    private static readonly TerrainTheme Theme = TerrainTheme.Default with
    {
        Surface = new BucketSetting(new SolidMaterial(Blocks.Grass), Depth: 1),
        Fill = new SolidMaterial(Blocks.Dirt),
        RimEdges = RimEdges.Void,
    };

    private static readonly PaintRule Sand = new(new SolidMaterial(Blocks.Sand), [new HeightMask(From: 6), new DepthMask(1)]);

    /// <summary>A 20 by 20 field topping out at y 5 with <paramref name="raised"/> columns a course higher, painted
    /// with a rule laying sand on every top course at y 6 or over.</summary>
    private static VoxelWorld Painted(IEnumerable<Column> raised, TerrainTheme theme, PaintRule rule)
    {
        var world = new VoxelWorld();
        var bump = raised.ToHashSet();
        var tops = new Dictionary<Column, int>();
        for (var x = 0; x < 20; x++)
            for (var z = 0; z < 20; z++)
            {
                var top = bump.Contains((x, z)) ? 7 : 6;
                for (var y = 0; y < top; y++) world.SetBlock(x, y, z, y == 0 ? Blocks.Bedrock : Blocks.Stone, 0);
                tops[(x, z)] = top;
            }
        TerrainPainter.Paint(world, new WorldProvenance(), tops, (_, _) => new CellPaint(theme, Rules: [rule]));
        return world;
    }

    private static IEnumerable<Column> Square(int x0, int z0, int side) =>
        Enumerable.Range(x0, side).SelectMany(x => Enumerable.Range(z0, side).Select(z => new Column(x, z)));

    [Test]
    public async Task A_patch_under_the_floor_takes_the_surface_round_it()
    {
        var world = Painted(Square(8, 8, 2), Theme, Sand);
        foreach (var (x, z) in Square(8, 8, 2))
            await Assert.That(world.GetBlock(x, 6, z).Id).IsEqualTo(Blocks.Grass);
    }

    [Test]
    public async Task A_floor_of_nought_keeps_every_patch()
    {
        var world = Painted(Square(8, 8, 2), Theme with { PatchFloor = 0 }, Sand);
        foreach (var (x, z) in Square(8, 8, 2))
            await Assert.That(world.GetBlock(x, 6, z).Id).IsEqualTo(Blocks.Sand);
    }

    [Test]
    public async Task A_patch_at_the_floor_keeps_its_own_surface()
    {
        var patch = Square(8, 8, 3).Concat(Square(11, 8, 1)).Concat(Square(11, 9, 1)).Concat(Square(11, 10, 1)).ToList();
        await Assert.That(patch.Count).IsEqualTo(TerrainTheme.DefaultPatchFloor);
        var world = Painted(patch, Theme, Sand);
        foreach (var (x, z) in patch)
            await Assert.That(world.GetBlock(x, 6, z).Id).IsEqualTo(Blocks.Sand);
    }

    [Test]
    public async Task A_rule_held_to_a_place_keeps_its_small_patch()
    {
        var held = Sand with { Masks = [.. Sand.Masks, new CellsMask(Square(8, 8, 2).ToHashSet())] };
        var world = Painted(Square(8, 8, 2), Theme, held);
        foreach (var (x, z) in Square(8, 8, 2))
            await Assert.That(world.GetBlock(x, 6, z).Id).IsEqualTo(Blocks.Sand);
    }

    /// <summary>Two images of one small patch on a board mirrored across x = 9.5 each take the same surface, and
    /// a patch the mirror carries onto itself is settled whole.</summary>
    [Test]
    public async Task Both_images_of_a_mirrored_patch_settle_alike()
    {
        static PatchColumn Column(SurfaceChoice choice, int x, int z) =>
            new(choice, Theme, (Math.Min(x, 19 - x), z), Held: false);
        var grass = new SurfaceChoice(TerrainBucket.Surface, null, new SolidMaterial(Blocks.Grass));
        var dirt = new SurfaceChoice(TerrainBucket.Surface, null, new SolidMaterial(Blocks.Dirt));
        var sand = new SurfaceChoice(TerrainBucket.Surface, Sand, new SolidMaterial(Blocks.Sand));
        var columns = new Dictionary<Column, PatchColumn>();
        for (var x = 0; x < 20; x++)
            for (var z = 0; z < 20; z++)
                columns[(x, z)] = Column(z < 10 ? grass : dirt, x, z);
        foreach (var (x, z) in new[] { (3, 9), (3, 10), (16, 9), (16, 10) }) columns[(x, z)] = Column(sand, x, z);

        var settled = SurfacePatches.Settle(columns);

        await Assert.That(settled[(3, 9)]).IsEqualTo(settled[(16, 9)]);
        await Assert.That(settled[(3, 10)]).IsEqualTo(settled[(16, 10)]);
        await Assert.That(settled[(3, 9)]).IsEqualTo(settled[(3, 10)]);
    }
}
